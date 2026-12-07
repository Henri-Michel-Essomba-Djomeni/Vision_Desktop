using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vision.Application.Models;
using Vision.Application.Scoring;

namespace Vision.Desktop.Services;

// Carte joueur PNG pour les packs de promotion : nom, poste, age, club,
// scores et radar, aux couleurs du theme, rendue hors ecran (RenderTargetBitmap).
public sealed class PlayerCardRenderer
{
    private static readonly CultureInfo Fr = Labels.Culture;
    private static readonly Brush Background = (Brush)new BrushConverter().ConvertFromString("#0E1A2E")!;
    private static readonly Brush Accent = (Brush)new BrushConverter().ConvertFromString("#22C55E")!;
    private static readonly Brush Text = (Brush)new BrushConverter().ConvertFromString("#E8EEF8")!;
    private static readonly Brush Muted = (Brush)new BrushConverter().ConvertFromString("#8A9AB8")!;

    public byte[] Render(PlayerProfileData data, byte[]? radarPng)
    {
        var player = data.Player;
        var score = data.Score;

        var root = new Border
        {
            Width = 1000,
            Height = 600,
            Background = Background,
            Padding = new Thickness(48)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(440) });
        root.Child = grid;

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new Border { Background = Accent, Height = 6, Width = 72, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 22) });
        left.Children.Add(new TextBlock
        {
            Text = player.FullName,
            FontSize = 52,
            FontWeight = FontWeights.Bold,
            Foreground = Text,
            FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
            TextWrapping = TextWrapping.Wrap
        });
        left.Children.Add(new TextBlock
        {
            Text = $"{Labels.Position(player.PrimaryPosition)} · {player.Age(DateTime.Today)} ans · {data.ClubName}",
            FontSize = 24,
            Foreground = Muted,
            Margin = new Thickness(0, 10, 0, 34)
        });
        left.Children.Add(ScoreLine("Niveau", score.CurrentAbility));
        left.Children.Add(ScoreLine("Potentiel", score.Potential));
        left.Children.Add(ScoreLine("Performance", score.Performance ?? 0, score.Performance.HasValue));
        left.Children.Add(ScoreLine("Talent global", score.TalentScore, topMargin: 14));
        if (!string.IsNullOrWhiteSpace(score.Archetype))
        {
            left.Children.Add(new TextBlock
            {
                Text = score.Archetype,
                FontSize = 20,
                FontStyle = FontStyles.Italic,
                Foreground = Muted,
                Margin = new Thickness(0, 26, 0, 0)
            });
        }
        grid.Children.Add(left);

        if (radarPng is { Length: > 0 })
        {
            try
            {
                var image = new Image
                {
                    Source = LoadImage(radarPng),
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(image, 1);
                grid.Children.Add(image);
            }
            catch { /* radar facultatif sur la carte */ }
        }

        root.Measure(new Size(1000, 600));
        root.Arrange(new Rect(0, 0, 1000, 600));
        root.UpdateLayout();

        var bitmap = new RenderTargetBitmap(1000, 600, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        bitmap.Freeze();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static UIElement ScoreLine(string label, double value, bool available = true, double topMargin = 8)
    {
        var grid = new Grid { Margin = new Thickness(0, topMargin, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(new TextBlock { Text = label, FontSize = 22, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        var valueBlock = new TextBlock
        {
            Text = available ? Math.Round(value).ToString("0", Fr) : "—",
            FontSize = 30,
            FontWeight = FontWeights.Bold,
            Foreground = Text,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(valueBlock, 1);
        grid.Children.Add(valueBlock);
        return grid;
    }

    private static BitmapImage LoadImage(byte[] png)
    {
        var image = new BitmapImage();
        using var stream = new MemoryStream(png);
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
