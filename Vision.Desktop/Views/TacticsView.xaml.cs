using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Views;

// Presentation uniquement : les gestes (glisser-deposer, clics) sont traduits
// en appels aux methodes du ViewModel, sans logique metier ici.
public partial class TacticsView : UserControl
{
    private Point _dragStart;
    private TacticsPlayerRow? _dragRow;

    public TacticsView()
    {
        InitializeComponent();
        Pitch.SlotClicked += (_, index) => ViewModel?.SelectSlot(index);
        Pitch.SlotRightClicked += (_, index) => ViewModel?.RemovePlayer(index);
        Pitch.PlayerDropped += (_, args) => ViewModel?.PlacePlayer(args.SlotIndex, args.PlayerId);
        PitchImageExportRequestedWire();
    }

    private TacticsViewModel? ViewModel => DataContext as TacticsViewModel;

    private void PitchImageExportRequestedWire()
    {
        // Abonnement tarde : le DataContext arrive apres la construction
        Loaded += (_, _) =>
        {
            if (ViewModel == null) return;
            ViewModel.PitchImageExportRequested -= OnPitchImageExport;
            ViewModel.PitchImageExportRequested += OnPitchImageExport;
        };
    }

    private void OnPitchImageExport(object? sender, string path)
    {
        try { Pitch.RenderToPng(path); }
        catch (Exception ex)
        {
            ViewModel?.StatusMessage = "Export image impossible : " + ex.Message;
        }
    }

    // ===== Glisser-deposer depuis le panneau des joueurs =====

    private void PlayerList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
        _dragStart = e.GetPosition(null);

    private void PlayerList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var item = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not TacticsPlayerRow row) return;
        var point = e.GetPosition(null);
        if (Math.Abs(point.X - _dragStart.X) < 6 && Math.Abs(point.Y - _dragStart.Y) < 6) return;

        _dragRow = row;
        DragDrop.DoDragDrop(item, row.Id.ToString(), DragDropEffects.Copy);
        _dragRow = null;
    }

    // ===== Banc : zones de depot =====

    private void Bench_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(typeof(string)))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Bench_Drop(object sender, DragEventArgs e)
    {
        if (sender is FrameworkElement { Tag: int slotIndex }
            && e.Data.GetData(typeof(string)) is string text
            && Guid.TryParse(text, out var playerId))
        {
            ViewModel?.PlacePlayer(slotIndex, playerId);
            e.Handled = true;
        }
    }

    private void Bench_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: int slotIndex })
        {
            ViewModel?.RemovePlayer(slotIndex);
            e.Handled = true;
        }
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match) return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
