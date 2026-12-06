using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Vision.Desktop.Controls;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Converters;

// Convertit une couleur semantique (BadgeKind) en brush du theme
public class BadgeKindToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        Mappers.BrushFor(value is BadgeKind kind ? kind : BadgeKind.Neutral);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
