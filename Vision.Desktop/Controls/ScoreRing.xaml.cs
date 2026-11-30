using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Vision.Desktop.Converters;

namespace Vision.Desktop.Controls;

// Anneau de score : arc calcule avec un StreamGeometry, anime en 600 ms
public partial class ScoreRing : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(ScoreRing), new PropertyMetadata(0.0, OnValueChanged));
    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(ScoreRing), new PropertyMetadata(""));
    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(ScoreRing), new PropertyMetadata(10.0, (d, _) => ((ScoreRing)d).Update()));
    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(ScoreRing), new PropertyMetadata(120.0, (d, _) => ((ScoreRing)d).Update()));
    private static readonly DependencyProperty DisplayValueProperty = DependencyProperty.Register(
        nameof(DisplayValue), typeof(double), typeof(ScoreRing), new PropertyMetadata(0.0, (d, _) => ((ScoreRing)d).Update()));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    private double DisplayValue { get => (double)GetValue(DisplayValueProperty); set => SetValue(DisplayValueProperty, value); }

    public ScoreRing() { InitializeComponent(); Loaded += (_, _) => Update(); }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var ring = (ScoreRing)d;
        double target = Math.Clamp((double)e.NewValue, 0, 100);
        var anim = new DoubleAnimation(ring.DisplayValue, target, TimeSpan.FromMilliseconds(600))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        ring.BeginAnimation(DisplayValueProperty, anim);
        ring.Update();
    }

    private void Update()
    {
        if (Host == null) return;
        double size = Size, t = Thickness;
        Host.Width = size; Host.Height = size;
        Track.Margin = new System.Windows.Thickness(t / 2);
        Track.StrokeThickness = t;
        Arc.StrokeThickness = t;
        Arc.Stroke = ScoreBrush.For(Value);
        ValueText.FontSize = size * 0.3;
        ValueText.Text = Math.Round(DisplayValue).ToString("0");
        Arc.Data = BuildArc(size, t, Math.Clamp(DisplayValue, 0, 100));
    }

    // Arc qui part du haut, balayage = valeur / 100 x 360 (plafonne a 359,99)
    private static Geometry BuildArc(double size, double thickness, double value)
    {
        double sweep = Math.Min(value / 100 * 360, 359.99);
        if (sweep <= 0) return Geometry.Empty;
        double c = size / 2, r = (size - thickness) / 2;
        double rad = sweep * Math.PI / 180;
        var start = new Point(c, c - r);
        var end = new Point(c + r * Math.Sin(rad), c - r * Math.Cos(rad));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new System.Windows.Size(r, r), 0, sweep > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}
