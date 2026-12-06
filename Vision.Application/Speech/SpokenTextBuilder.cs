using System.Text.RegularExpressions;
using Vision.Application.Models;
using Vision.Application.Scoring;

namespace Vision.Application.Speech;

// Transforme la justification structuree en phrases naturelles pour la voix.
// Aucun symbole lu tel quel : pas de slash, plus, point milieu ni tiret ;
// les chiffres sont ecrits en lettres. Sortie deterministe.
public static partial class SpokenTextBuilder
{
    private static readonly string[] Months =
    [
        "janvier", "février", "mars", "avril", "mai", "juin",
        "juillet", "août", "septembre", "octobre", "novembre", "décembre"
    ];

    // Un segment par section non vide, dans l'ordre d'affichage du panneau
    public static IReadOnlyList<SpeechSegment> Build(ScoreResult score)
    {
        ArgumentNullException.ThrowIfNull(score);
        var segments = new List<SpeechSegment>
        {
            new(nameof(JustificationSection.Summary), BuildSummary(score))
        };

        foreach (var section in new[]
        {
            JustificationSection.Strengths, JustificationSection.Weaknesses,
            JustificationSection.Potential, JustificationSection.Style,
            JustificationSection.Warnings, JustificationSection.Conclusion
        })
        {
            var items = score.Justification
                .Where(j => JustificationBuilder.SectionOf(j) == section).ToList();
            if (items.Count == 0) continue;

            var text = section switch
            {
                JustificationSection.Strengths => Join(items.Select(i => AttributeSentence(i, false))),
                JustificationSection.Weaknesses => Join(items.Select(i => AttributeSentence(i, true))),
                JustificationSection.Potential => Join(items.Select(PotentialSentence)),
                JustificationSection.Style => Join(items.Select(StyleSentence)),
                JustificationSection.Warnings => Join(items.Select(WarningSentence)),
                JustificationSection.Conclusion => Join(items.Select(ConclusionSentence)),
                _ => ""
            };
            if (!string.IsNullOrWhiteSpace(text))
                segments.Add(new SpeechSegment(section.ToString(), text));
        }
        return segments;
    }

    private static string BuildSummary(ScoreResult score)
    {
        var perf = score.Performance.HasValue
            ? $"performance {Words(ScoreInt(score.Performance.Value))}."
            : "performance non disponible.";
        return $"Score global {Words(ScoreInt(score.TalentScore))} sur cent. " +
               $"Niveau {Words(ScoreInt(score.CurrentAbility))}, potentiel {Words(ScoreInt(score.Potential))}, {perf}";
    }

    // « Vitesse : quatre vingt huit. Soit vingt huit points au dessus de la moyenne des ailiers. »
    private static string AttributeSentence(JustificationItem item, bool weakness)
    {
        if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Value))
            return EnsurePeriod(Sanitize(item.Text));

        var title = weakness ? LowerFirst(item.Title) : item.Title;
        var prefix = weakness ? "Point faible, " : "";
        var sentence = $"{prefix}{title} : {Spell(ParseFirstInt(item.Value) ?? 0)}.";
        if (TryParseSigned(item.Delta, out var delta) && delta != 0)
        {
            var direction = delta > 0 ? "au dessus" : "en dessous";
            sentence += $" Soit {Spell(Math.Abs(delta))} points {direction} de {ReferenceOf(item)}.";
        }
        return sentence;
    }

    private static string PotentialSentence(JustificationItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Title) && string.IsNullOrWhiteSpace(item.Value))
            return EnsurePeriod(Sanitize(item.Text));

        var sentences = new List<string>();
        var age = ParseFirstInt(item.Title);
        if (age.HasValue) sentences.Add($"Le joueur a {Spell(age.Value)} ans.");

        if (!string.IsNullOrWhiteSpace(item.Value))
        {
            var margin = ParseFirstInt(item.Value);
            sentences.Add(margin.HasValue && item.Value.Contains('+')
                ? $"Marge de progression estimée : {Spell(margin.Value)} points."
                : "Peu de marge de progression.");
        }

        var delta = item.Delta?.Trim() ?? "";
        if (delta.StartsWith("↑")) sentences.Add("Tendance en hausse.");
        else if (delta.StartsWith("↓")) sentences.Add("Tendance en baisse.");
        else if (item.Detail?.Contains("non évaluable", StringComparison.OrdinalIgnoreCase) == true)
            sentences.Add("Tendance non évaluable, moins de deux évaluations.");
        else if (delta.StartsWith("→")) sentences.Add("Tendance stable.");
        else if (!string.IsNullOrWhiteSpace(item.Detail))
            sentences.Add(EnsurePeriod(Sanitize(item.Detail)));

        return Join(sentences);
    }

    private static string StyleSentence(JustificationItem item)
    {
        var label = !string.IsNullOrWhiteSpace(item.Value) ? item.Value : item.Text;
        return EnsurePeriod(Sanitize(label.TrimStart().StartsWith("Style", StringComparison.OrdinalIgnoreCase)
            ? label
            : $"Style de jeu : {label}"));
    }

    private static string WarningSentence(JustificationItem item) =>
        EnsurePeriod(Sanitize(string.IsNullOrWhiteSpace(item.Detail) ? item.Text : item.Detail));

    private static string ConclusionSentence(JustificationItem item)
    {
        var sentences = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Value))
            sentences.Add($"Recommandation : {Sanitize(item.Value)}.");
        var detail = string.IsNullOrWhiteSpace(item.Detail) ? item.Text : item.Detail;
        if (!string.IsNullOrWhiteSpace(detail) &&
            !string.Equals(detail.Trim(), item.Value?.Trim(), StringComparison.Ordinal))
            sentences.Add(EnsurePeriod(Sanitize(detail)));
        return Join(sentences);
    }

    // « par rapport à la moyenne des ailiers » devient « la moyenne des ailiers »
    private static string ReferenceOf(JustificationItem item)
    {
        var detail = item.Detail?.Trim() ?? "";
        const string prefix = "par rapport à ";
        if (detail.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            detail = detail[prefix.Length..].Trim();
        if (detail.Contains("référence", StringComparison.OrdinalIgnoreCase))
            return "la référence du poste";
        return string.IsNullOrWhiteSpace(detail) ? "la moyenne du poste" : Sanitize(detail);
    }

    // ===== Nettoyage et nombres =====

    // Retire les symboles et convertit les chiffres (dates, decimales, comptes) en lettres
    public static string Sanitize(string text)
    {
        var result = DatePattern().Replace(text, m =>
            $"{Words(int.Parse(m.Groups[1].Value))} {Months[int.Parse(m.Groups[2].Value) - 1]} {Spell(int.Parse(m.Groups[3].Value))}");
        result = result.Replace("%", " pour cent")
            .Replace("≤", " inférieur ou égal à ")
            .Replace("≥", " supérieur ou égal à ")
            .Replace("+", " plus ")
            .Replace("/", " sur ")
            .Replace("·", ", ")
            .Replace("(", "")
            .Replace(")", "")
            .Replace("-", " ");
        result = NumberPattern().Replace(result, m =>
            m.Groups[2].Success
                ? $"{Words(Clamp100(int.Parse(m.Groups[1].Value)))} virgule {Words(Clamp100(int.Parse(m.Groups[2].Value)))}"
                : Spell(int.Parse(m.Groups[1].Value)));
        result = SpacesBeforePunctuation().Replace(result, "$1");
        return string.Join(" ", result.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Words(int value) => NombreEnLettres.ToWords(Math.Clamp(value, 0, 100));
    private static int Clamp100(int value) => Math.Clamp(value, 0, 100);
    private static int ScoreInt(double value) => Clamp100((int)Math.Round(value, MidpointRounding.AwayFromZero));

    // Nombres au dela de 100 (annees, jours perdus...) : centaines et milliers en toutes lettres
    private static string Spell(int value)
    {
        if (value < 0) return "moins " + Spell(-value);
        if (value <= 100) return NombreEnLettres.ToWords(value);
        if (value < 1000)
        {
            var hundreds = value / 100;
            var rest = value % 100;
            var head = hundreds == 1 ? "cent" : Words(hundreds) + " cents";
            return rest == 0 ? head : head + " " + NombreEnLettres.ToWords(rest);
        }
        var thousands = value / 1000;
        var remainder = value % 1000;
        var thousandsHead = Spell(thousands) + " mille";
        return remainder == 0 ? thousandsHead : thousandsHead + " " + Spell(remainder);
    }

    private static int? ParseFirstInt(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var match = FirstIntPattern().Match(text);
        return match.Success && int.TryParse(match.Value, out var value) ? value : null;
    }

    private static bool TryParseSigned(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim();
        var sign = trimmed.StartsWith('-') ? -1 : 1;
        var parsed = ParseFirstInt(trimmed);
        if (parsed == null) return false;
        value = sign * parsed.Value;
        return true;
    }

    private static string Join(IEnumerable<string> sentences) =>
        string.Join(" ", sentences.Where(s => !string.IsNullOrWhiteSpace(s)));

    private static string EnsurePeriod(string sentence)
    {
        var trimmed = sentence.Trim();
        return trimmed.EndsWith('.') || trimmed.EndsWith('!') ? trimmed : trimmed + ".";
    }

    private static string LowerFirst(string text) =>
        text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    [GeneratedRegex(@"\b(\d{1,2})/(\d{1,2})/(\d{4})\b")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"\b(\d+)(?:[.,](\d+))?\b")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"\s+([.,])")]
    private static partial Regex SpacesBeforePunctuation();

    [GeneratedRegex(@"-?\d+")]
    private static partial Regex FirstIntPattern();
}
