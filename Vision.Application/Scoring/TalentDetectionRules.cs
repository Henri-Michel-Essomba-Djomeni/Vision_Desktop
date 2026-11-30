using Vision.Application.Models;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Regles pures de filtrage et de classement de la detection
public static class TalentDetectionRules
{
    public static bool Matches(TalentSearchCriteria criteria, int age, Position position, ScoreResult score,
        ScoringConfig config)
    {
        if (criteria.Position != null && position != criteria.Position.Value) return false;
        if (criteria.MaxAge != null && age > criteria.MaxAge.Value) return false;
        if (criteria.MinTalentScore != null && score.TalentScore < criteria.MinTalentScore.Value) return false;
        if (criteria.OnlyHighPotential && score.Potential < config.GemMinPotential) return false;
        if (criteria.ExcludeHighInjuryRisk && score.RiskLevel == RiskLevel.High) return false;
        return true;
    }

    // Score de talent decroissant, puis confiance decroissante
    public static IReadOnlyList<TalentRanking> Rank(IEnumerable<TalentRanking> items)
    {
        var ordered = items.OrderByDescending(i => i.Score.TalentScore)
            .ThenByDescending(i => i.Score.Confidence)
            .ToList();
        for (int i = 0; i < ordered.Count; i++) ordered[i].Rank = i + 1;
        return ordered;
    }
}
