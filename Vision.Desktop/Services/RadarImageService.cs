using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vision.Desktop.Controls;

namespace Vision.Desktop.Services;

public interface IRadarImageService
{
    // Rend le radar hors ecran en PNG pour l'insertion dans le PDF
    byte[] RenderPng(IReadOnlyList<string> axes, IReadOnlyList<RadarSeries> series);
}

public class RadarImageService : IRadarImageService
{
    public byte[] RenderPng(IReadOnlyList<string> axes, IReadOnlyList<RadarSeries> series)
    {
        const int width = 680;
        const int height = 420;

        // Le radar utilise les ressources du theme : on lui donne un fond sombre
        // pour que les libelles clairs restent lisibles dans le rapport.
        var chart = new RadarChart { Axes = axes, Series = series, Width = width, Height = height };
        var border = new Border
        {
            Width = width, Height = height,
            Background = new SolidColorBrush(Color.FromRgb(7, 13, 26)),
            Child = chart
        };
        border.Measure(new Size(width, height));
        border.Arrange(new Rect(0, 0, width, height));
        border.UpdateLayout();

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(border);
        bitmap.Freeze();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
