using Vision.Application.Models;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Niveau actuel (CA) : moyenne ponderee par poste, puis ponderation temporelle
public static class CurrentAbilityCalculator
{
    private static readonly double[] Coefficients = { 0.5, 0.3, 0.2 };

    // CA d'une seule evaluation : somme(poids x valeur) / somme(poids)
    public static double? EvaluationScore(IReadOnlyDictionary<AttributeKey, int> values, Position position, ScoringConfig config)
    {
        if (!config.Weights.TryGetValue(position, out var weights)) return null;
        double sum = 0, total = 0;
        foreach (var (attr, weight) in weights)
        {
            if (!values.TryGetValue(attr, out var v)) continue;
            sum += weight * v;
            total += weight;
        }
        return total > 0 ? sum / total : null;
    }

    // 3 evaluations les plus recentes : 0,5 / 0,3 / 0,2 (renormalises s'il y en a moins)
    public static double Compute(IEnumerable<EvaluationSnapshot> evaluations, Position position, ScoringConfig config)
    {
        var latest = evaluations.OrderByDescending(e => e.Date)
            .Select(e => EvaluationScore(e.Values, position, config))
            .Where(s => s.HasValue).Select(s => s!.Value).Take(3).ToList();
        if (latest.Count == 0) return 0;
        double acc = 0, wsum = 0;
        for (int i = 0; i < latest.Count; i++) { acc += Coefficients[i] * latest[i]; wsum += Coefficients[i]; }
        return acc / wsum;
    }

    // Serie chronologique des CA par evaluation (pour la tendance)
    public static List<(DateTime Date, double Score)> Series(IEnumerable<EvaluationSnapshot> evaluations, Position position, ScoringConfig config)
    {
        var list = new List<(DateTime, double)>();
        foreach (var e in evaluations.OrderBy(e => e.Date))
        {
            var s = EvaluationScore(e.Values, position, config);
            if (s.HasValue) list.Add((e.Date, s.Value));
        }
        return list;
    }

    // Valeur de chaque attribut, ponderee par recence comme le CA
    public static Dictionary<AttributeKey, double> AttributeProfile(IEnumerable<EvaluationSnapshot> evaluations)
    {
        var latest = evaluations.OrderByDescending(e => e.Date).Take(3).ToList();
        var result = new Dictionary<AttributeKey, double>();
        foreach (var attr in Enum.GetValues<AttributeKey>())
        {
            double acc = 0, wsum = 0;
            for (int i = 0; i < latest.Count; i++)
                if (latest[i].Values.TryGetValue(attr, out var v)) { acc += Coefficients[i] * v; wsum += Coefficients[i]; }
            if (wsum > 0) result[attr] = acc / wsum;
        }
        return result;
    }
}
