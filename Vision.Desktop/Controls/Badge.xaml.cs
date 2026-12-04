using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vision.Desktop.Controls;

public enum BadgeKind { Success, Warning, Danger, Info, InfoLight, Neutral }

public partial class Badge : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(Badge), new PropertyMetadata("", (d, _) => ((Badge)d).Apply()));
    public static readonly DependencyProperty KindProperty =
        DependencyProperty.Register(nameof(Kind), typeof(BadgeKind), typeof(Badge), new PropertyMetadata(BadgeKind.Neutral, (d, _) => ((Badge)d).Apply()));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public BadgeKind Kind { get => (BadgeKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }

    public Badge() { InitializeComponent(); Apply(); }

    private void Apply()
    {
        if (Label == null) return;
        Label.Text = Text;
        // Couleurs alignees sur la table semantique du theme
        var (bg, fg, glyph) = Kind switch
        {
            BadgeKind.Success => ("#2A22C55E", "#4ADE80", "●"),
            BadgeKind.Warning => ("#2AF59E0B", "#FBBF24", "▲"),
            BadgeKind.Danger => ("#2AEF4444", "#F87171", "■"),
            BadgeKind.Info => ("#2A3B82F6", "#93C5FD", "●"),
            BadgeKind.InfoLight => ("#2293C5FD", "#BFDBFE", "●"),
            _ => ("#338A9AB8", "#D2DCEE", "●")
        };
        Pill.Background = (Brush)new BrushConverter().ConvertFromString(bg)!;
        Label.Foreground = (Brush)new BrushConverter().ConvertFromString(fg)!;
        Glyph.Text = glyph;
        Glyph.Foreground = (Brush)new BrushConverter().ConvertFromString(fg)!;
    }
}
