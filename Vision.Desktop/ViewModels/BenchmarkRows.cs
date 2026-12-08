using System.Windows.Media;
using Vision.Application.Models;

namespace Vision.Desktop.ViewModels;

// Ligne d'indicateur du benchmark : barre de percentile, fleche et libelle.
// Vert au dessus de la moyenne haute, rouge nettement en dessous, neutre sinon.
public sealed record BenchmarkIndicatorRow(string Label, double Percentile, string BandLabel)
{
    public double PercentileClamped => Math.Clamp(Percentile, 0, 100);

    public string Arrow => Percentile > 50 ? "▲" : Percentile < 50 ? "▼" : "—";

    public Brush ArrowBrush =>
        Percentile >= 65 ? Res("Brush.Success", Brushes.SeaGreen)
        : Percentile <= 35 ? Res("Brush.Danger", Brushes.IndianRed)
        : Res("Brush.TextMuted", Brushes.Gray);

    public string Detail => $"{BandLabel} · {Math.Round(PercentileClamped)} %";

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;

    public static IReadOnlyList<BenchmarkIndicatorRow> From(BenchmarkResult result) =>
        result.Indicators
            .Select(i => new BenchmarkIndicatorRow(i.Label, i.Percentile, i.BandLabel))
            .ToList();
}
