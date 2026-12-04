using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Converters;

public static class ScoreBrush
{
    // Source unique : <50 rouge, 50-64 orange, 65-79 bleu, >=80 vert
    public static Brush For(double score) => Mappers.BrushFor(Mappers.ScoreKind(score));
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
