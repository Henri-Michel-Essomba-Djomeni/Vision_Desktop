using System.Globalization;
using System.Windows.Data;

namespace Vision.Desktop.Converters;

// Sert a cocher le bouton du menu correspondant a l'ecran courant
public class StringEqualsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        string.Equals(value as string, parameter as string, StringComparison.Ordinal);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
