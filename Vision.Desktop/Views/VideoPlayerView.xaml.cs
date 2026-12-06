using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Vision.Desktop.Controls;
using Vision.Desktop.ViewModels;
using Vision.Domain.Enums;

namespace Vision.Desktop.Views;

// Lecteur : MediaElement pilote par le ViewModel (evenements de lecture et
// de saut), marqueurs colores cliquables sur la barre de temps et touches
// rapides actives hors des zones de saisie.
public partial class VideoPlayerView : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private VideoPlayerViewModel? _viewModel;
    private bool _scrubbing;

    public VideoPlayerView()
    {
        InitializeComponent();
        _timer.Tick += OnTimerTick;
        DataContextChanged += OnDataContextChanged;
        MarkerCanvas.SizeChanged += (_, _) => RebuildDots();
        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) =>
        {
            _timer.Stop();
            try { Player1.Pause(); Player2.Pause(); } catch { /* lecteur deja ferme */ }
        };
    }

    private VideoPlayerViewModel? Vm => _viewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.PlaybackRequested -= OnPlaybackRequested;
            _viewModel.SeekRequested -= OnSeekRequested;
            _viewModel.MarkersChanged -= OnMarkersChanged;
            _viewModel.Markers.CollectionChanged -= OnMarkersCollectionChanged;
            if (_viewModel is INotifyPropertyChanged oldNotifier)
                oldNotifier.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = e.NewValue as VideoPlayerViewModel;
        if (_viewModel == null) return;

        _viewModel.PlaybackRequested += OnPlaybackRequested;
        _viewModel.SeekRequested += OnSeekRequested;
        _viewModel.MarkersChanged += OnMarkersChanged;
        _viewModel.Markers.CollectionChanged += OnMarkersCollectionChanged;
        if (_viewModel is INotifyPropertyChanged newVm)
            newVm.PropertyChanged += OnViewModelPropertyChanged;
        ApplySpeed();
    }

    // SpeedRatio n'est pas une propriete de dependance : application manuelle
    private void ApplySpeed()
    {
        if (Vm == null) return;
        try
        {
            Player1.SpeedRatio = Vm.Speed;
            Player2.SpeedRatio = Vm.Speed;
        }
        catch { /* lecteur pas encore charge */ }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VideoPlayerViewModel.DurationSec))
            Dispatcher.InvokeAsync(RebuildDots);
        else if (e.PropertyName == nameof(VideoPlayerViewModel.Speed))
            ApplySpeed();
        else if (e.PropertyName == nameof(VideoPlayerViewModel.MediaSource))
            Dispatcher.InvokeAsync(ApplySpeed);
    }

    private void OnMarkersCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildDots();

    private void OnMarkersChanged(object? sender, EventArgs e) => RebuildDots();

    private void OnPlaybackRequested(object? sender, bool play)
    {
        try
        {
            if (play)
            {
                Player1.Play();
                if (Player2.Visibility == Visibility.Visible) Player2.Play();
            }
            else
            {
                Player1.Pause();
                Player2.Pause();
            }
        }
        catch { /* element pas encore charge */ }
    }

    private void OnSeekRequested(object? sender, double seconds)
    {
        try { Player1.Position = TimeSpan.FromSeconds(Math.Max(0, seconds)); } catch { /* pas encore ouvert */ }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (Vm == null) return;
        try
        {
            if (Player1.NaturalDuration.HasTimeSpan)
            {
                Vm.OnPositionTick(Player1.Position.TotalSeconds, Player1.NaturalDuration.TimeSpan.TotalSeconds);
            }
            if (!_scrubbing && Vm.DurationSec > 0)
                TimelineSlider.Value = Math.Clamp(Vm.CurrentPositionSec, 0, Vm.DurationSec);
        }
        catch { /* lecteur en cours de fermeture */ }
    }

    private void OnMediaOpened(object sender, RoutedEventArgs e)
    {
        if (Vm == null) return;
        var duration = Player1.NaturalDuration.HasTimeSpan ? Player1.NaturalDuration.TimeSpan.TotalSeconds : 0;
        Vm.OnMediaOpened(duration);
        RebuildDots();
    }

    private void OnMediaEnded(object sender, RoutedEventArgs e) => Vm?.OnMediaEnded();

    private void OnMediaFailed(object sender, ExceptionRoutedEventArgs e) => Vm?.OnMediaFailed();

    // Molette de la barre : positionnement pendant le glissement uniquement
    private void OnTimelineMouseDown(object sender, MouseButtonEventArgs e) => _scrubbing = true;

    private void OnTimelineMouseUp(object sender, MouseButtonEventArgs e)
    {
        _scrubbing = false;
        Vm?.SeekTo(TimelineSlider.Value);
    }

    private void OnTimelineValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_scrubbing) Vm?.SeekTo(e.NewValue);
    }

    // Points colores sur la barre de temps, cliquables vers le marqueur
    private void RebuildDots()
    {
        MarkerCanvas.Children.Clear();
        if (Vm == null || Vm.DurationSec <= 0) return;
        var width = MarkerCanvas.ActualWidth;
        if (width <= 0) return;

        foreach (var marker in Vm.Markers)
        {
            var fraction = Math.Clamp(marker.TimeSec / Vm.DurationSec, 0, 1);
            var button = new Button
            {
                Width = 14,
                Height = 14,
                Padding = new Thickness(0),
                ToolTip = $"{marker.TimeText} · {marker.Label}",
                Background = BrushFor(marker.Kind),
                BorderThickness = new Thickness(0),
                Tag = marker
            };
            button.Template = DotTemplate();
            button.Click += OnMarkerDotClick;
            Canvas.SetLeft(button, fraction * width - 7);
            Canvas.SetTop(button, (MarkerCanvas.ActualHeight - 14) / 2);
            MarkerCanvas.Children.Add(button);
        }
    }

    private ControlTemplate DotTemplate()
    {
        var template = new ControlTemplate(typeof(Button));
        var factory = new FrameworkElementFactory(typeof(Border));
        factory.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        factory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Background)));
        template.VisualTree = factory;
        return template;
    }

    private void OnMarkerDotClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: VideoMarkerRow row } && Vm != null)
            Vm.SeekToMarkerCommand.Execute(row);
    }

    private Brush BrushFor(BadgeKind kind) => Mappers.BrushFor(kind);

    // Touches rapides : seulement hors des zones de saisie de texte
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm == null || IsTextInputFocused()) return;

        var type = e.Key switch
        {
            Key.D => VideoMarkerType.Dribble,
            Key.P => VideoMarkerType.Pass,
            Key.T => VideoMarkerType.Shot,
            Key.X => VideoMarkerType.Defense,
            Key.G => VideoMarkerType.Goal,
            Key.E => VideoMarkerType.Mistake,
            Key.N => VideoMarkerType.Note,
            _ => (VideoMarkerType?)null
        };
        if (type == null) return;
        e.Handled = true;
        Vm.AddMarkerCommand.Execute(type.Value);
    }

    private bool IsTextInputFocused()
    {
        var focused = Keyboard.FocusedElement;
        return focused is TextBox or PasswordBox
               || (focused is ComboBox { IsEditable: true });
    }
}
