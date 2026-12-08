using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vision.Application.Tactics;

namespace Vision.Desktop.Controls;

// Vue d'un poste sur le terrain (initiales, score, disponibilite, capitaine)
public sealed record PitchSlotView(
    int SlotIndex,
    string PositionLabel,
    double X,
    double Y,
    Guid? PlayerId,
    string? PlayerName,
    double? TalentScore,
    AvailabilityStatus? Availability,
    string? AvailabilityText,
    bool IsCaptain);

// Depot d'un joueur sur un poste (glisser-deposer du panneau vers le terrain)
public sealed record PitchDropEventArgs(int SlotIndex, Guid PlayerId);

// Terrain de tactique dessine en Canvas : les tuiles sont reconstruites depuis
// les donnees du ViewModel ; le controle ne fait que remonter les gestes
// (clic, clic droit, depot) au ViewModel par evenements, sans logique metier.
public partial class TacticsPitch : UserControl
{
    private const double TileSize = 78;

    public static readonly DependencyProperty SlotsProperty = DependencyProperty.Register(
        nameof(Slots), typeof(IReadOnlyList<PitchSlotView>), typeof(TacticsPitch),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSlotsChanged));

    public static readonly DependencyProperty SelectedSlotIndexProperty = DependencyProperty.Register(
        nameof(SelectedSlotIndex), typeof(int), typeof(TacticsPitch),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender, OnSlotsChanged));

    public static readonly DependencyProperty HighlightPlayerIdProperty = DependencyProperty.Register(
        nameof(HighlightPlayerId), typeof(Guid?), typeof(TacticsPitch),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSlotsChanged));

    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(TacticsPitch),
        new FrameworkPropertyMetadata(false));

    public IReadOnlyList<PitchSlotView>? Slots
    {
        get => (IReadOnlyList<PitchSlotView>?)GetValue(SlotsProperty);
        set => SetValue(SlotsProperty, value);
    }

    public int SelectedSlotIndex
    {
        get => (int)GetValue(SelectedSlotIndexProperty);
        set => SetValue(SelectedSlotIndexProperty, value);
    }

    public Guid? HighlightPlayerId
    {
        get => (Guid?)GetValue(HighlightPlayerIdProperty);
        set => SetValue(HighlightPlayerIdProperty, value);
    }

    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    // Gestes remontes aux vues (qui les traduisent en commandes du ViewModel)
    public event EventHandler<int>? SlotClicked;
    public event EventHandler<int>? SlotRightClicked;
    public event EventHandler<PitchDropEventArgs>? PlayerDropped;

    public TacticsPitch()
    {
        InitializeComponent();
    }

    private static void OnSlotsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TacticsPitch pitch && pitch.SlotsLayer != null)
            pitch.RebuildTiles();
    }

    private void RebuildTiles()
    {
        SlotsLayer.Children.Clear();
        if (Slots == null) return;

        foreach (var slot in Slots)
        {
            var tile = BuildTile(slot);
            Canvas.SetLeft(tile, slot.X * 900 - TileSize / 2);
            Canvas.SetTop(tile, (1 - slot.Y) * 600 - TileSize / 2);
            SlotsLayer.Children.Add(tile);
        }
    }

    private Border BuildTile(PitchSlotView slot)
    {
        var filled = slot.PlayerId.HasValue;
        var selected = slot.SlotIndex == SelectedSlotIndex;
        var highlighted = filled && HighlightPlayerId.HasValue && slot.PlayerId == HighlightPlayerId;

        var tile = new Border
        {
            Width = TileSize,
            Height = TileSize,
            CornerRadius = new CornerRadius(TileSize / 2),
            Background = filled ? ScoreBrush(slot.TalentScore) : Brushes.Transparent,
            BorderBrush = selected || highlighted
                ? Res("Brush.Primary", Brushes.DodgerBlue)
                : filled ? new SolidColorBrush(Color.FromArgb(160, 15, 23, 42))
                         : Res("Brush.TextMuted", Brushes.Gray),
            BorderThickness = new Thickness(selected || highlighted ? 3.5 : 1.5),
            ToolTip = BuildToolTip(slot),
            Cursor = IsReadOnly ? Cursors.Arrow : Cursors.Hand,
            AllowDrop = !IsReadOnly
        };

        var grid = new Grid();
        var center = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        center.Children.Add(new TextBlock
        {
            Text = filled ? Initials(slot.PlayerName) : (slot.SlotIndex + 1).ToString(),
            FontSize = filled ? 19 : 15,
            FontWeight = FontWeights.Bold,
            Foreground = filled
                ? new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A))
                : Res("Brush.TextMuted", Brushes.Gray),
            HorizontalAlignment = HorizontalAlignment.Center
        });
        if (filled && slot.TalentScore.HasValue)
        {
            center.Children.Add(new TextBlock
            {
                Text = Math.Round(slot.TalentScore.Value).ToString("0"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)),
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }
        grid.Children.Add(center);

        if (filled && slot.IsCaptain)
        {
            var badge = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = Res("Brush.Warning", Brushes.Orange),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 2, 0)
            };
            badge.Child = new TextBlock
            {
                Text = "C",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(badge);
        }

        if (filled && slot.Availability is AvailabilityStatus.Unavailable or AvailabilityStatus.Reserve)
        {
            var alert = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = slot.Availability == AvailabilityStatus.Unavailable
                    ? Res("Brush.Danger", Brushes.IndianRed)
                    : Res("Brush.Warning", Brushes.Orange),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2, 2, 0, 0)
            };
            alert.Child = new TextBlock
            {
                Text = "!",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(alert);
        }

        tile.Child = grid;

        var index = slot.SlotIndex;
        tile.MouseLeftButtonDown += (_, _) => SlotClicked?.Invoke(this, index);
        tile.MouseRightButtonUp += (_, e) =>
        {
            SlotRightClicked?.Invoke(this, index);
            e.Handled = true;
        };
        tile.DragOver += (_, e) =>
        {
            if (!IsReadOnly && e.Data.GetDataPresent(typeof(string)))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        };
        tile.Drop += (_, e) =>
        {
            if (!IsReadOnly && e.Data.GetData(typeof(string)) is string text
                && Guid.TryParse(text, out var playerId))
            {
                PlayerDropped?.Invoke(this, new PitchDropEventArgs(index, playerId));
                e.Handled = true;
            }
        };
        return tile;
    }

    private static string BuildToolTip(PitchSlotView slot)
    {
        var text = slot.PlayerId.HasValue
            ? $"{slot.PositionLabel} — {slot.PlayerName}"
            : $"{slot.PositionLabel} — poste libre";
        if (!string.IsNullOrWhiteSpace(slot.AvailabilityText))
            text += $"\n{slot.AvailabilityText}";
        if (slot.IsCaptain) text += "\nCapitaine";
        return text;
    }

    private static string Initials(string? playerName)
    {
        if (string.IsNullOrWhiteSpace(playerName)) return "?";
        var parts = playerName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1
            ? parts[0][..1].ToUpperInvariant()
            : (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }

    // Couleur du score : memes seuils que Mappers.ScoreKind (80/65/50)
    private static Brush ScoreBrush(double? score) => Res(score switch
    {
        >= 80 => "Brush.Success",
        >= 65 => "Brush.Primary",
        >= 50 => "Brush.Warning",
        _ => "Brush.Danger"
    }, Brushes.DodgerBlue);

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;

    // Export PNG du terrain (rendu hors ecran a taille fixe)
    public void RenderToPng(string path, double width = 1200, double height = 800)
    {
        var viewbox = PitchViewbox;
        viewbox.Measure(new Size(width, height));
        viewbox.Arrange(new Rect(0, 0, width, height));
        var bitmap = new RenderTargetBitmap(
            (int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(viewbox);
        viewbox.InvalidateArrange();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
