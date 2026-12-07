using Vision.Application.Models;
using Vision.Application.Speech;

namespace Vision.Application.Benchmark;

// Phrases deterministes du benchmark, sans symbole, lisibles a voix haute
// (nombres en lettres via NombreEnLettres, aucun tiret).
public static class BenchmarkTextBuilder
{
    public static IReadOnlyList<string> Build(BenchmarkResult result, string positionPluralLabel,
        int ageMin, int ageMax)
    {
        if (!result.IsSufficient)
        {
            return ["Échantillon insuffisant : moins de cinq joueurs comparables, même après élargissement des critères."];
        }

        var sentences = new List<string>();
        var sampleText = result.SampleSize <= 100
            ? NombreEnLettres.ToWords(result.SampleSize)
            : result.SampleSize.ToString();
        var widenedHint = result.WidenedSteps.Count > 0
            ? $" Échantillon élargi : {result.WidenedSteps[0].ToLowerInvariant()}."
            : "";

        var talent = result.Indicators.FirstOrDefault(i => i.Key == "talent")
                     ?? result.Indicators.FirstOrDefault(i => i.Key == "niveau");
        if (talent != null)
        {
            var top = (int)Math.Round(100 - talent.Percentile);
            var rank = top <= 0
                ? "parmi les meilleurs de la cohorte"
                : $"dans les {NombreEnLettres.ToWords(Math.Clamp(top, 0, 100))} pour cent meilleurs";
            sentences.Add(
                $"Parmi les {positionPluralLabel} de {WordNumber(ageMin)} à {WordNumber(ageMax)} ans " +
                $"(échantillon de {sampleText} joueurs), ton niveau actuel est {rank}.{widenedHint}");
        }

        var progression = result.Indicators.FirstOrDefault(i => i.Key == "progression3mois");
        if (progression != null)
            sentences.Add($"Ta progression sur trois mois est {BandPhrase(progression.BandLabel)}.");

        var radar = result.Indicators.Where(i => i.Key.StartsWith("radar:", StringComparison.Ordinal)).ToList();
        if (radar.Count > 0)
        {
            var strongest = radar.OrderByDescending(i => i.Percentile).First();
            sentences.Add($"Ton axe le plus fort est {LowerFirst(strongest.Label)}.");
            var weakest = radar.OrderBy(i => i.Percentile).First();
            if (weakest.Key != strongest.Key)
                sentences.Add($"Ton axe à travailler est {LowerFirst(weakest.Label)}.");
        }

        if (sentences.Count == 0)
            sentences.Add("Comparaison disponible pour ton poste.");
        return sentences.Take(5).ToList();
    }

    private static string BandPhrase(string band) => band switch
    {
        "nettement au-dessus" => "nettement au dessus de la moyenne",
        "au-dessus" => "au dessus de la moyenne",
        "en dessous" => "en dessous de la moyenne",
        "nettement en dessous" => "nettement en dessous de la moyenne",
        _ => "dans la moyenne"
    };

    private static string WordNumber(int value) =>
        value is >= 0 and <= 100 ? NombreEnLettres.ToWords(value) : value.ToString();

    private static string LowerFirst(string text) =>
        text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
