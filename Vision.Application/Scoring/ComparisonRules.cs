using Vision.Application.Models;
namespace Vision.Application.Scoring;

// Calculs purs du comparateur (axes attributs et ecarts)
public static class ComparisonRules
{
    // Un axe est gagne par le ou les joueurs qui detiennent la meilleure valeur
    public static IReadOnlyList<int> AttributesWon(IReadOnlyList<IReadOnlyList<double>> series)
    {
        var won = new int[series.Count];
        if (series.Count == 0) return won;
        int axes = series.Min(s => s.Count);
        for (int a = 0; a < axes; a++)
        {
            double max = series.Max(s => s[a]);
            for (int i = 0; i < series.Count; i++)
                if (Math.Abs(series[i][a] - max) < 1e-9) won[i]++;
        }
        return won;
    }

    // Les trois ecarts les plus marquants : meilleur joueur - plus faible adversaire
    public static IReadOnlyList<BiggestEdge> BiggestEdges(IReadOnlyList<string> axes,
        IReadOnlyList<IReadOnlyList<double>> series, IReadOnlyList<string> names, int count = 3)
    {
        var edges = new List<BiggestEdge>();
        if (series.Count < 2) return edges;
        int n = Math.Min(axes.Count, series.Min(s => s.Count));
        for (int a = 0; a < n; a++)
        {
            int winner = 0;
            for (int i = 1; i < series.Count; i++)
                if (series[i][a] > series[winner][a]) winner = i;
            double other = series.Where((_, i) => i != winner).Min(s => s[a]);
            double delta = Math.Round(series[winner][a] - other, 1);
            edges.Add(new BiggestEdge(axes[a], names[winner], delta,
                $"+{delta:0.#} {axes[a]} — {names[winner]}"));
        }
        return edges.OrderByDescending(e => e.Delta).Take(count).ToList();
    }

    public static double Per90(int total, int minutes) => minutes <= 0 ? 0 : total * 90.0 / minutes;
}
