using System.Globalization;
using System.Windows.Data;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Converters;

// Niveau de message vers sa couleur semantique (Mappers.MessageBrush)
public sealed class MessageLevelToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        Mappers.MessageBrush(value is MessageLevel level ? level : MessageLevel.Info);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
