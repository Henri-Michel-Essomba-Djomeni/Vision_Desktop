using Vision.Application.Models;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Phrases en francais avec les chiffres reels (sortie deterministe)
public static class JustificationBuilder
{
    private static string N0(double v) => Math.Round(v, MidpointRounding.AwayFromZero).ToString("0", Labels.Culture);
    private static string Signed(double v) => Math.Round(v, MidpointRounding.AwayFromZero).ToString("+0;-0;0", Labels.Culture);
    private static string Plural(int n, string word) => $"{n} {word}{(n > 1 ? "s" : "")}";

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
            $"Score global {N0(r.TalentScore)}/100 (niveau {N0(r.CurrentAbility)}, potentiel {N0(r.Potential)}, {perf})."));

        // Points forts et faibles
        string peerText = input.PeerAverages == null
            ? "par rapport à la référence (60)"
            : $"par rapport à la moyenne des {Labels.PositionPlural(input.Position)}";
        foreach (var d in r.Strengths)
            items.Add(new JustificationItem(JustificationKind.Positive,
                $"{Labels.Attribute(d.Attribute)} {N0(d.Value)} ({Signed(d.DeltaVsPeers)} {peerText})."));
        foreach (var d in r.Weaknesses)
            items.Add(new JustificationItem(JustificationKind.Warning,
                $"Point faible : {Labels.Attribute(d.Attribute)} {N0(d.Value)} ({Signed(d.DeltaVsPeers)} {peerText})."));

        // Age et potentiel
        int margin = PotentialCalculator.AgeMargin(input.Age);
        string trendText = trend.SlopePer6Months is null ? "tendance non évaluable (moins de 2 évaluations)"
            : trend.SlopePer6Months > 0.5 ? $"tendance positive ({trend.SlopePer6Months.Value.ToString("+0.0;-0.0", Labels.Culture)} points par 6 mois)"
            : trend.SlopePer6Months < -0.5 ? $"tendance négative ({trend.SlopePer6Months.Value.ToString("+0.0;-0.0", Labels.Culture)} points par 6 mois)"
            : "tendance stable";
        items.Add(new JustificationItem(JustificationKind.Info, margin > 0
            ? $"À {input.Age} ans, marge de progression estimée à +{margin} points, {trendText}."
            : $"À {input.Age} ans, peu de marge de progression attendue, {trendText}."));

        // Style
        items.Add(new JustificationItem(JustificationKind.Text, $"Style de jeu : {r.Archetype}."));

        // Avertissements
        if (r.Confidence < config.MinConfidence)
            items.Add(new JustificationItem(JustificationKind.Warning,
                $"Confiance faible : {Plural(input.Evaluations.Count, "évaluation")}, {Plural(input.Matches.Count, "match")}. Données insuffisantes pour une recommandation ferme."));
        if (injury.Level == RiskLevel.High)
            items.Add(new JustificationItem(JustificationKind.Warning,
                $"Risque de blessure élevé ({N0(injury.Risk)}/100) : {Plural(injury.InjuriesLast12Months, "blessure")} sur 12 mois, {N0(injury.DaysLost12Months)} jours d'indisponibilité{(injury.RecurrentZones > 0 ? ", zone récurrente" : "")}."));
        foreach (var inj in input.Injuries.Where(i => i.IsActive))
            items.Add(new JustificationItem(JustificationKind.Warning,
                $"Blessure active : {inj.BodyPart} (depuis le {inj.StartDate.ToString("dd/MM/yyyy", Labels.Culture)})."));

        // Conclusion
        items.Add(new JustificationItem(JustificationKind.Text,
            $"Recommandation : {Labels.Recommendation(r.Recommendation)}. {profileRule} {recommendationRule}"));
        return items;
    }
}
