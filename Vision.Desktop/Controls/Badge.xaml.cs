using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vision.Desktop.Controls;

public enum BadgeKind { Success, Warning, Danger, Info, Neutral }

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
        var (bg, fg) = Kind switch
        {
            BadgeKind.Success => ("#2222C55E", "#22C55E"),
            BadgeKind.Warning => ("#22F59E0B", "#F59E0B"),
            BadgeKind.Danger => ("#22EF4444", "#EF4444"),
            BadgeKind.Info => ("#223B82F6", "#60A5FA"),
            _ => ("#2A8A9AB8", "#B6C2D9")
        };
        Pill.Background = (Brush)new BrushConverter().ConvertFromString(bg)!;
        Label.Foreground = (Brush)new BrushConverter().ConvertFromString(fg)!;
    }
}
