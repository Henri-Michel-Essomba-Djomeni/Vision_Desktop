using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Vision.Desktop.Controls;

public class RadarSeries
{
    public string Name { get; set; } = "";
    public string ColorHex { get; set; } = "#38BDF8";
    public IReadOnlyList<double> Values { get; set; } = Array.Empty<double>();
}

// Radar dessine directement dans OnRender (aucune dependance externe)
public class RadarChart : FrameworkElement
{
    private static FrameworkPropertyMetadata Meta(object? def) => new(def, FrameworkPropertyMetadataOptions.AffectsRender);

    public static readonly DependencyProperty AxesProperty = DependencyProperty.Register(
        nameof(Axes), typeof(IReadOnlyList<string>), typeof(RadarChart), Meta(null));
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series), typeof(IReadOnlyList<RadarSeries>), typeof(RadarChart), Meta(null));
    public static readonly DependencyProperty MaxProperty = DependencyProperty.Register(
        nameof(Max), typeof(double), typeof(RadarChart), Meta(100.0));
    public static readonly DependencyProperty LevelsProperty = DependencyProperty.Register(
        nameof(Levels), typeof(int), typeof(RadarChart), Meta(5));

    public IReadOnlyList<string>? Axes { get => (IReadOnlyList<string>?)GetValue(AxesProperty); set => SetValue(AxesProperty, value); }
    public IReadOnlyList<RadarSeries>? Series { get => (IReadOnlyList<RadarSeries>?)GetValue(SeriesProperty); set => SetValue(SeriesProperty, value); }
    public double Max { get => (double)GetValue(MaxProperty); set => SetValue(MaxProperty, value); }
    public int Levels { get => (int)GetValue(LevelsProperty); set => SetValue(LevelsProperty, value); }

    protected override Size MeasureOverride(Size a) =>
        new(double.IsInfinity(a.Width) ? 320 : a.Width, double.IsInfinity(a.Height) ? 320 : a.Height);

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;

    protected override void OnRender(DrawingContext dc)
    {
        var axes = Axes;
        if (axes == null || axes.Count < 3) return;

        int n = axes.Count;
        double w = ActualWidth, h = ActualHeight;
        double cx = w / 2, cy = h / 2;
        double radius = Math.Min(w / 2 - 70, h / 2 - 24);
        if (radius < 20) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var gridPen = new Pen(Res("Brush.Border", Brushes.DimGray), 1);
        var labelBrush = Res("Brush.TextMuted", Brushes.Gray);
        var typeface = new Typeface(new FontFamily("Inter, Segoe UI Variable, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        Point PointAt(int i, double r)
        {
            double angle = -Math.PI / 2 + 2 * Math.PI * i / n;
            return new Point(cx + r * Math.Cos(angle), cy + r * Math.Sin(angle));
        }

        // Polygones de grille
        for (int level = 1; level <= Levels; level++)
        {
            double r = radius * level / Levels;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(PointAt(0, r), false, true);
                for (int i = 1; i < n; i++) ctx.LineTo(PointAt(i, r), true, false);
            }
            dc.DrawGeometry(null, gridPen, g);
        }

        // Axes et libelles
        for (int i = 0; i < n; i++)
        {
            dc.DrawLine(gridPen, new Point(cx, cy), PointAt(i, radius));
            var text = new FormattedText(axes[i], CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 11, labelBrush, dpi);
            var p = PointAt(i, radius + 12);
            double cos = Math.Cos(-Math.PI / 2 + 2 * Math.PI * i / n);
            double x = cos > 0.3 ? p.X : cos < -0.3 ? p.X - text.Width : p.X - text.Width / 2;
            dc.DrawText(text, new Point(x, p.Y - text.Height / 2));
        }

        // Series : polygone rempli a 30 %, contour de 2 px, points
        if (Series == null) return;
        foreach (var s in Series)
        {
            if (s.Values.Count < n) continue;
            var color = (Color)ColorConverter.ConvertFromString(s.ColorHex);
            var fill = new SolidColorBrush(color) { Opacity = 0.3 };
            var pen = new Pen(new SolidColorBrush(color), 2) { LineJoin = PenLineJoin.Round };

            var pts = new Point[n];
            for (int i = 0; i < n; i++)
                pts[i] = PointAt(i, radius * Math.Clamp(s.Values[i] / Max, 0, 1));

            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(pts[0], true, true);
                for (int i = 1; i < n; i++) ctx.LineTo(pts[i], true, false);
            }
            dc.DrawGeometry(fill, pen, g);
            foreach (var p in pts) dc.DrawEllipse(new SolidColorBrush(color), null, p, 3.5, 3.5);
        }
    }
}
