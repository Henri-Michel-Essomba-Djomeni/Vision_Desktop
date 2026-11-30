using Vision.Application.Abstractions;
using Vision.Application.Models;
namespace Vision.Application.Scoring;

// Moteur de scoring en C# pur : meme entree = meme sortie
public class ScoringEngine : IScoringEngine
{
    public ScoreResult Compute(PlayerScoringInput input, ScoringConfig config)
    {
        var series = CurrentAbilityCalculator.Series(input.Evaluations, input.Position, config);
        double ca = CurrentAbilityCalculator.Compute(input.Evaluations, input.Position, config);
        var trend = PotentialCalculator.Trend(series);
        double pot = series.Count == 0 ? ca : PotentialCalculator.Compute(ca, input.Age, trend.Factor);
        double? perf = PerformanceCalculator.Compute(input.Matches, input.Position);

        // Sans match, le score est recalcule sans la performance (poids renormalises : 0,60 / 0,40 par defaut)
        double talent = perf is null
            ? (config.WeightCurrent * ca + config.WeightPotential * pot) / Math.Max(1e-9, config.WeightCurrent + config.WeightPotential)
            : config.WeightCurrent * ca + config.WeightPotential * pot + config.WeightPerformance * perf.Value;

        var injury = InjuryRiskCalculator.Compute(input.Injuries, input.Age, input.AsOf, config);
        double confidence = Confidence(input);

        var (profile, profileRule) = ProfileClassifier.Classify(input.Age, pot, talent, config);
        var (rec, recRule) = ProfileClassifier.Recommend(profile, confidence, injury.Level, config);
        var archetype = ProfileClassifier.Archetype(input.Position, CurrentAbilityCalculator.AttributeProfile(input.Evaluations));
        var (strengths, weaknesses) = JustificationBuilder.ComputeDeltas(input, config);

        var result = new ScoreResult
        {
            CurrentAbility = ca, Potential = pot, Performance = perf, TalentScore = talent,
            Confidence = confidence, InjuryRisk = injury.Risk, RiskLevel = injury.Level,
            Profile = profile, Archetype = archetype, Recommendation = rec,
            Strengths = strengths, Weaknesses = weaknesses
        };
        result.Justification = JustificationBuilder.Build(input, result, config, trend, injury, profileRule, recRule);
        return result;
    }

    // Indice de confiance de 0 a 1
    public static double Confidence(PlayerScoringInput input)
    {
        double minutes = input.Matches.Sum(m => (double)m.MinutesPlayed);
        return 0.4 * Math.Min(1, input.Evaluations.Count / 3.0)
             + 0.4 * Math.Min(1, input.Matches.Count / 10.0)
             + 0.2 * Math.Min(1, minutes / 900.0);
    }
}
