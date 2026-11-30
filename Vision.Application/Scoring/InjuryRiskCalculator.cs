using Vision.Application.Models;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

public record InjuryRiskResult(double Risk, RiskLevel Level, int InjuriesLast12Months, double DaysLost12Months, int RecurrentZones);

public static class InjuryRiskCalculator
{
    public static InjuryRiskResult Compute(IEnumerable<InjurySnapshot> injuries, int age, DateTime asOf, ScoringConfig config)
    {
        var list = injuries.ToList();
        var last12 = list.Where(i => i.StartDate >= asOf.AddMonths(-12) && i.StartDate <= asOf).ToList();
        double daysLost = last12.Sum(i => i.DaysLost);

        // Zones du corps blessees au moins 2 fois sur 24 mois
        int recurrent = list.Where(i => i.StartDate >= asOf.AddMonths(-24) && i.StartDate <= asOf)
            .GroupBy(i => i.BodyPart.Trim().ToLowerInvariant())
            .Count(g => g.Count() >= 2);

        double ageRisk = age >= 32 ? 15 : age >= 29 ? 8 : 0;
        double risk = Math.Clamp(10 * last12.Count + 0.3 * daysLost + 12 * recurrent + ageRisk, 0, 100);
        return new InjuryRiskResult(risk, LevelFor(risk, config), last12.Count, daysLost, recurrent);
    }

    public static RiskLevel LevelFor(double risk, ScoringConfig config) =>
        risk >= config.InjuryHighThreshold ? RiskLevel.High
        : risk >= config.InjuryModerateThreshold ? RiskLevel.Moderate
        : RiskLevel.Low;
}
