using System.Globalization;
using System.Windows.Data;
using Vision.Application.Display;

namespace Vision.Desktop.Converters;

// Objet quelconque vers texte lisible pour les listes (regle 21, voir AGENT.md)
public sealed class DisplayTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        DisplayText.Resolve(value);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
