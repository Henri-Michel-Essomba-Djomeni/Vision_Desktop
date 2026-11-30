using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Vision.Desktop.Controls;

public record TrendPoint(string Label, double Value);

// Courbe d'evolution avec remplissage en degrade (dessin direct, sans dependance)
public class TrendChart : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points), typeof(IReadOnlyList<TrendPoint>), typeof(TrendChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<TrendPoint>? Points
    {
        get => (IReadOnlyList<TrendPoint>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    protected override Size MeasureOverride(Size a) =>
        new(double.IsInfinity(a.Width) ? 400 : a.Width, double.IsInfinity(a.Height) ? 240 : a.Height);

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var muted = Res("Brush.TextMuted", Brushes.Gray);
        var family = new FontFamily("Inter, Segoe UI Variable, Segoe UI");
        var typeface = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var boldFace = new Typeface(family, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

        FormattedText T(string s, double size, Brush b, Typeface? face = null) =>
            new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face ?? typeface, size, b, dpi);

        var pts = Points;
        if (pts == null || pts.Count == 0)
        {
            var msg = T("Pas encore assez de données", 13, muted);
            dc.DrawText(msg, new Point((w - msg.Width) / 2, (h - msg.Height) / 2));
            return;
        }

        const double padL = 40, padR = 24, padT = 24, padB = 30;
        double plotW = Math.Max(10, w - padL - padR), plotH = Math.Max(10, h - padT - padB);

        double lo = Math.Max(0, Math.Floor((pts.Min(p => p.Value) - 5) / 5) * 5);
        double hi = Math.Min(100, Math.Ceiling((pts.Max(p => p.Value) + 5) / 5) * 5);
        if (hi - lo < 10) hi = lo + 10;

        double X(int i) => pts.Count == 1 ? padL + plotW / 2 : padL + plotW * i / (pts.Count - 1);
        double Y(double v) => padT + plotH * (1 - (v - lo) / (hi - lo));

        // Grille horizontale et echelle
        var gridPen = new Pen(Res("Brush.Border", Brushes.DimGray), 1) { DashStyle = new DashStyle(new double[] { 3, 4 }, 0) };
        for (int g = 0; g <= 4; g++)
        {
            double v = lo + (hi - lo) * g / 4, y = Y(v);
            dc.DrawLine(gridPen, new Point(padL, y), new Point(padL + plotW, y));
            var label = T(Math.Round(v).ToString("0"), 10, muted);
            dc.DrawText(label, new Point(padL - label.Width - 8, y - label.Height / 2));
        }

        var green = Res("Brush.Primary", Brushes.SeaGreen);
        var greenColor = (green as SolidColorBrush)?.Color ?? Colors.SeaGreen;
        var linePts = pts.Select((p, i) => new Point(X(i), Y(p.Value))).ToList();

        // Aire sous la courbe + courbe lissee
        if (linePts.Count > 1)
        {
            var area = new StreamGeometry();
            using (var ctx = area.Open())
            {
                ctx.BeginFigure(new Point(linePts[0].X, padT + plotH), true, true);
                ctx.LineTo(linePts[0], true, false);
                for (int i = 1; i < linePts.Count; i++)
                {
                    double mx = (linePts[i - 1].X + linePts[i].X) / 2;
                    ctx.BezierTo(new Point(mx, linePts[i - 1].Y), new Point(mx, linePts[i].Y), linePts[i], true, false);
                }
                ctx.LineTo(new Point(linePts[^1].X, padT + plotH), true, false);
            }
            var fill = new LinearGradientBrush(Color.FromArgb(90, greenColor.R, greenColor.G, greenColor.B),
                Color.FromArgb(0, greenColor.R, greenColor.G, greenColor.B), 90);
            dc.DrawGeometry(fill, null, area);

            var line = new StreamGeometry();
            using (var ctx = line.Open())
            {
                ctx.BeginFigure(linePts[0], false, false);
                for (int i = 1; i < linePts.Count; i++)
                {
                    double mx = (linePts[i - 1].X + linePts[i].X) / 2;
                    ctx.BezierTo(new Point(mx, linePts[i - 1].Y), new Point(mx, linePts[i].Y), linePts[i], true, false);
                }
            }
            dc.DrawGeometry(null, new Pen(green, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, line);
        }

        // Points, etiquettes des mois, valeur du dernier point
        var dotFill = Res("Brush.Background", Brushes.Black);
        int step = pts.Count > 8 ? 2 : 1;
        for (int i = 0; i < pts.Count; i++)
        {
            bool last = i == pts.Count - 1;
            dc.DrawEllipse(dotFill, new Pen(green, 2), linePts[i], last ? 5.5 : 4, last ? 5.5 : 4);
            if (i % step == 0 || last)
            {
                var m = T(pts[i].Label, 10, muted);
                dc.DrawText(m, new Point(linePts[i].X - m.Width / 2, padT + plotH + 8));
            }
        }
        var lastLabel = T(Math.Round(pts[^1].Value).ToString("0"), 12, Res("Brush.Text", Brushes.White), boldFace);
        dc.DrawText(lastLabel, new Point(linePts[^1].X - lastLabel.Width / 2, linePts[^1].Y - 24));
    }
}
