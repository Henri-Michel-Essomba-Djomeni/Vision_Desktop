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

    // Detail complet du calcul, sans changer aucun resultat de Compute :
    // chaque etape reutilise les memes calculateurs et les memes formules.
    public static ScoreBreakdown Explain(PlayerScoringInput input, ScoringConfig config)
    {
        var result = new ScoringEngine().Compute(input, config);

        // Niveau actuel : memes evaluations retenues que Compute (3 dernieres notees)
        var ranked = input.Evaluations.OrderByDescending(e => e.Date)
            .Select(e => (Snapshot: e, Score: CurrentAbilityCalculator.EvaluationScore(e.Values, input.Position, config)))
            .Where(x => x.Score.HasValue)
            .Take(3)
            .ToList();
        var coefficients = new[] { 0.5, 0.3, 0.2 };
        var weightSum = ranked.Select((_, i) => coefficients[i]).Sum();
        var evaluations = new List<EvaluationBreakdown>();
        for (var i = 0; i < ranked.Count; i++)
        {
            var (snapshot, score) = ranked[i];
            var attributes = new List<WeightedAttributeBreakdown>();
            double weightedSum = 0, totalWeight = 0;
            foreach (var (attr, weight) in config.Weights[input.Position])
            {
                if (!snapshot.Values.TryGetValue(attr, out var value)) continue;
                attributes.Add(new WeightedAttributeBreakdown(attr, weight, value, weight * value));
                weightedSum += weight * value;
                totalWeight += weight;
            }
            evaluations.Add(new EvaluationBreakdown(
                snapshot.Date, attributes, weightedSum, totalWeight, score!.Value,
                coefficients[i], weightSum > 0 ? coefficients[i] / weightSum : 0));
        }
        var currentAbility = new CurrentAbilityBreakdown(evaluations, result.CurrentAbility);

        // Potentiel
        var series = CurrentAbilityCalculator.Series(input.Evaluations, input.Position, config);
        var trend = PotentialCalculator.Trend(series);
        var potential = new PotentialBreakdown(
            input.Age,
            PotentialCalculator.AgeMargin(input.Age),
            trend.SlopePer6Months,
            trend.Factor,
            result.CurrentAbility,
            result.Potential);

        // Performance (detail calcule par le meme calculateur)
        var performance = PerformanceCalculator.Explain(input.Matches, input.Position);

        // Score de talent
        var perfUsed = result.Performance.HasValue;
        var talent = new TalentBreakdown(
            config.WeightCurrent,
            config.WeightPotential,
            perfUsed ? config.WeightPerformance : null,
            result.CurrentAbility,
            result.Potential,
            result.Performance,
            perfUsed,
            result.TalentScore);

        // Confiance : les trois termes
        var minutes = input.Matches.Sum(m => (double)m.MinutesPlayed);
        var confidence = new ConfidenceBreakdown(
            0.4 * Math.Min(1, input.Evaluations.Count / 3.0),
            0.4 * Math.Min(1, input.Matches.Count / 10.0),
            0.2 * Math.Min(1, minutes / 900.0),
            result.Confidence);

        // Risque de blessure : les termes du calcul
        var injury = InjuryRiskCalculator.Compute(input.Injuries, input.Age, input.AsOf, config);
        var ageRisk = input.Age >= 32 ? 15 : input.Age >= 29 ? 8 : 0;
        var injuryRisk = new InjuryRiskBreakdown(
            injury.InjuriesLast12Months,
            injury.DaysLost12Months,
            injury.RecurrentZones,
            ageRisk,
            injury.Risk,
            injury.Level);

        // Profil et recommandation : regles ordonnees avec verdicts
        var (profile, winningRule, rules) = ProfileClassifier.ExplainRules(
            input.Age, result.Potential, result.TalentScore, config);
        var profileBreakdown = new ProfileBreakdown(rules, profile, winningRule);
        var (recommendation, recRule) = ProfileClassifier.Recommend(
            profile, result.Confidence, injury.Level, config);

        return new ScoreBreakdown(
            currentAbility, potential, performance, talent, confidence,
            injuryRisk, profileBreakdown,
            new RecommendationBreakdown(recommendation, recRule),
            result);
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
