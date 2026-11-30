namespace Vision.Application.Scoring;

// Potentiel (POT) : marge d'age modulee par la tendance des evaluations
public static class PotentialCalculator
{
    public record TrendResult(double Factor, double? SlopePer6Months);

    public static int AgeMargin(int age) => age switch
    {
        <= 16 => 18, 17 => 16, 18 => 14, 19 => 12, 20 => 10, 21 => 8,
        22 => 6, 23 => 4, 24 => 3, 25 => 2, _ => 0
    };

    // Regression lineaire des CA_eval en fonction du temps (mois)
    public static TrendResult Trend(IReadOnlyList<(DateTime Date, double Score)> series)
    {
        if (series.Count < 2) return new TrendResult(0.5, null);
        var t0 = series.Min(s => s.Date);
        var xs = series.Select(s => (s.Date - t0).TotalDays / 30.4375).ToArray();
        var ys = series.Select(s => s.Score).ToArray();
        double mx = xs.Average(), my = ys.Average();
        double denom = xs.Sum(x => (x - mx) * (x - mx));
        if (denom < 1e-9) return new TrendResult(0.5, null);
        double num = 0;
        for (int i = 0; i < xs.Length; i++) num += (xs[i] - mx) * (ys[i] - my);
        double slope6 = num / denom * 6;
        return new TrendResult(Math.Clamp(slope6 / 3, 0, 1), slope6);
    }

    public static double Compute(double currentAbility, int age, double trendFactor) =>
        Math.Clamp(currentAbility + AgeMargin(age) * (0.5 + 0.5 * trendFactor), 0, 100);
}
