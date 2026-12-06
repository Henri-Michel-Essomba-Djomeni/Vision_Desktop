using Vision.Application.Models;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Phrases en francais avec les chiffres reels (sortie deterministe)
public static class JustificationBuilder
{
    private static string N0(double v) => Math.Round(v, MidpointRounding.AwayFromZero).ToString("0", Labels.Culture);
    private static string Signed(double v) => Math.Round(v, MidpointRounding.AwayFromZero).ToString("+0;-0;0", Labels.Culture);
    private static string Plural(int n, string word) => $"{n} {word}{(n > 1 ? "s" : "")}";

    // Section effective : champs structures si presents, sinon repli sur Kind/Text (anciens items)
    public static JustificationSection SectionOf(JustificationItem item)
    {
        if (item.Section != JustificationSection.Summary) return item.Section;
        if (item.Kind == JustificationKind.Positive) return JustificationSection.Strengths;
        if (item.Kind == JustificationKind.Warning)
            return item.Text.StartsWith("Point faible") ? JustificationSection.Weaknesses : JustificationSection.Warnings;
        if (item.Text.StartsWith("Style")) return JustificationSection.Style;
        if (item.Text.StartsWith("Recommandation")) return JustificationSection.Conclusion;
        if (item.Kind == JustificationKind.Info && !item.Text.StartsWith("Score global"))
            return JustificationSection.Potential;
        return JustificationSection.Summary;
    }

    // 3 points forts et 2 points faibles par rapport a la moyenne du poste (repli : 60)
    public static (List<AttributeDelta> Strengths, List<AttributeDelta> Weaknesses) ComputeDeltas(PlayerScoringInput input, ScoringConfig config)
    {
        if (!config.Weights.TryGetValue(input.Position, out var weights)) return (new(), new());
        var profile = CurrentAbilityCalculator.AttributeProfile(input.Evaluations);

        var all = weights.Keys.Where(profile.ContainsKey).Select(a =>
        {
            double peer = input.PeerAverages != null && input.PeerAverages.TryGetValue(a, out var p) ? p : 60.0;
            return new AttributeDelta(a, profile[a], profile[a] - peer);
        }).ToList();

        var strengths = all.OrderByDescending(d => d.DeltaVsPeers).ThenBy(d => d.Attribute).Take(3).ToList();
        var weaknesses = all.Where(d => !strengths.Contains(d)).OrderBy(d => d.DeltaVsPeers).ThenBy(d => d.Attribute).Take(2).ToList();
        return (strengths, weaknesses);
    }

    public static List<JustificationItem> Build(PlayerScoringInput input, ScoreResult r, ScoringConfig config,
        PotentialCalculator.TrendResult trend, InjuryRiskResult injury, string profileRule, string recommendationRule)
    {
        var items = new List<JustificationItem>();

        // Resume
        string perf = r.Performance is null ? "performance non disponible" : $"performance {N0(r.Performance.Value)}";
        items.Add(new JustificationItem(JustificationKind.Info,
            $"Score global {N0(r.TalentScore)}/100 (niveau {N0(r.CurrentAbility)}, potentiel {N0(r.Potential)}, {perf}).",
            JustificationSection.Summary,
            Title: "Score global",
            Value: N0(r.TalentScore),
            Detail: $"Niveau {N0(r.CurrentAbility)} · potentiel {N0(r.Potential)} · {perf}."));

        // Points forts et faibles, avec valeur joueur, delta signe et moyenne du poste
        string peerText = input.PeerAverages == null
            ? "par rapport à la référence (60)"
            : $"par rapport à la moyenne des {Labels.PositionPlural(input.Position)}";
        foreach (var d in r.Strengths)
            items.Add(new JustificationItem(JustificationKind.Positive,
                $"{Labels.Attribute(d.Attribute)} {N0(d.Value)} ({Signed(d.DeltaVsPeers)} {peerText}).",
                JustificationSection.Strengths,
                Title: Labels.Attribute(d.Attribute),
                Value: N0(d.Value),
                Delta: Signed(d.DeltaVsPeers),
                Detail: peerText,
                PeerValue: d.Value - d.DeltaVsPeers));
        foreach (var d in r.Weaknesses)
            items.Add(new JustificationItem(JustificationKind.Warning,
                $"Point faible : {Labels.Attribute(d.Attribute)} {N0(d.Value)} ({Signed(d.DeltaVsPeers)} {peerText}).",
                JustificationSection.Weaknesses,
                Title: Labels.Attribute(d.Attribute),
                Value: N0(d.Value),
                Delta: Signed(d.DeltaVsPeers),
                Detail: peerText,
                PeerValue: d.Value - d.DeltaVsPeers));

        // Age et potentiel : marge, fleche de tendance et pente sur 6 mois
        int margin = PotentialCalculator.AgeMargin(input.Age);
        string trendText = trend.SlopePer6Months is null ? "tendance non évaluable (moins de 2 évaluations)"
            : trend.SlopePer6Months > 0.5 ? $"tendance positive ({trend.SlopePer6Months.Value.ToString("+0.0;-0.0", Labels.Culture)} points par 6 mois)"
            : trend.SlopePer6Months < -0.5 ? $"tendance négative ({trend.SlopePer6Months.Value.ToString("+0.0;-0.0", Labels.Culture)} points par 6 mois)"
            : "tendance stable";
        string arrow = trend.SlopePer6Months is null ? "→"
            : trend.SlopePer6Months > 0.5 ? "↑"
            : trend.SlopePer6Months < -0.5 ? "↓"
            : "→";
        items.Add(new JustificationItem(JustificationKind.Info, margin > 0
            ? $"À {input.Age} ans, marge de progression estimée à +{margin} points, {trendText}."
            : $"À {input.Age} ans, peu de marge de progression attendue, {trendText}.",
            JustificationSection.Potential,
            Title: $"À {input.Age} ans",
            Value: margin > 0 ? $"+{margin} points" : "Peu de marge",
            Delta: trend.SlopePer6Months is null
                ? arrow
                : $"{arrow} {trend.SlopePer6Months.Value.ToString("+0.0;-0.0", Labels.Culture)} points / 6 mois",
            Detail: trendText));

        // Style
        items.Add(new JustificationItem(JustificationKind.Text, $"Style de jeu : {r.Archetype}.",
            JustificationSection.Style,
            Title: "Style de jeu",
            Value: r.Archetype));

        // Avertissements structurees (titre court + chiffre, phrase complete conservee)
        if (r.Confidence < config.MinConfidence)
        {
            var text = $"Confiance faible : {Plural(input.Evaluations.Count, "évaluation")}, {Plural(input.Matches.Count, "match")}. Données insuffisantes pour une recommandation ferme.";
            items.Add(new JustificationItem(JustificationKind.Warning, text,
                JustificationSection.Warnings,
                Title: "Confiance faible",
                Value: $"{Math.Round(r.Confidence * 100, MidpointRounding.AwayFromZero).ToString("0", Labels.Culture)} %",
                Detail: text));
        }
        if (injury.Level == RiskLevel.High)
        {
            var text = $"Risque de blessure élevé ({N0(injury.Risk)}/100) : {Plural(injury.InjuriesLast12Months, "blessure")} sur 12 mois, {N0(injury.DaysLost12Months)} jours d'indisponibilité{(injury.RecurrentZones > 0 ? ", zone récurrente" : "")}.";
            items.Add(new JustificationItem(JustificationKind.Warning, text,
                JustificationSection.Warnings,
                Title: "Risque de blessure élevé",
                Value: $"{N0(injury.Risk)}/100",
                Detail: text));
        }
        foreach (var inj in input.Injuries.Where(i => i.IsActive))
        {
            var text = $"Blessure active : {inj.BodyPart} (depuis le {inj.StartDate.ToString("dd/MM/yyyy", Labels.Culture)}).";
            items.Add(new JustificationItem(JustificationKind.Warning, text,
                JustificationSection.Warnings,
                Title: "Blessure active",
                Value: inj.BodyPart,
                Detail: text));
        }

        // Conclusion : badge de recommandation + regles declenchees en une phrase
        items.Add(new JustificationItem(JustificationKind.Text,
            $"Recommandation : {Labels.Recommendation(r.Recommendation)}. {profileRule} {recommendationRule}",
            JustificationSection.Conclusion,
            Title: "Recommandation",
            Value: Labels.Recommendation(r.Recommendation),
            Detail: $"{profileRule} {recommendationRule}".Trim()));
        return items;
    }
}
