using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Vision.Desktop.Converters;

public static class ScoreBrush
{
    // < 50 rouge ; 50-64 orange ; 65-79 bleu ; >= 80 vert
    public static Brush For(double score)
    {
        string key = score < 50 ? "Brush.Danger" : score < 65 ? "Brush.Warning" : score < 80 ? "Brush.Accent" : "Brush.Primary";
        return System.Windows.Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }
}

public class ScoreToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double d = value switch { double x => x, int i => i, float f => f, _ => 0 };
        return ScoreBrush.For(d);
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
