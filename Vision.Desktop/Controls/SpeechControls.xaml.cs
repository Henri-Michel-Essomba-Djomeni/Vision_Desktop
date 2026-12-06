using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Vision.Desktop.Services;

namespace Vision.Desktop.Controls;

// Barre de lecture vocale liee aux proprietes et commandes du ViewModel hote
public partial class SpeechControls : UserControl
{
    public static readonly DependencyProperty ListenCommandProperty = DependencyProperty.Register(
        nameof(ListenCommand), typeof(ICommand), typeof(SpeechControls), new PropertyMetadata(null));
    public static readonly DependencyProperty PauseResumeCommandProperty = DependencyProperty.Register(
        nameof(PauseResumeCommand), typeof(ICommand), typeof(SpeechControls), new PropertyMetadata(null));
    public static readonly DependencyProperty StopCommandProperty = DependencyProperty.Register(
        nameof(StopCommand), typeof(ICommand), typeof(SpeechControls), new PropertyMetadata(null));
    public static readonly DependencyProperty IsSpeakingProperty = DependencyProperty.Register(
        nameof(IsSpeaking), typeof(bool), typeof(SpeechControls), new PropertyMetadata(false));
    public static readonly DependencyProperty IsPausedProperty = DependencyProperty.Register(
        nameof(IsPaused), typeof(bool), typeof(SpeechControls), new PropertyMetadata(false));
    public static readonly DependencyProperty SpeechEnabledProperty = DependencyProperty.Register(
        nameof(SpeechEnabled), typeof(bool), typeof(SpeechControls), new PropertyMetadata(true));
    public static readonly DependencyProperty RateProperty = DependencyProperty.Register(
        nameof(Rate), typeof(double), typeof(SpeechControls), new PropertyMetadata(1.0));
    public static readonly DependencyProperty VoicesProperty = DependencyProperty.Register(
        nameof(Voices), typeof(IReadOnlyList<SpeechVoice>), typeof(SpeechControls), new PropertyMetadata(null));
    public static readonly DependencyProperty SelectedVoiceProperty = DependencyProperty.Register(
        nameof(SelectedVoice), typeof(SpeechVoice), typeof(SpeechControls), new PropertyMetadata(null));

    public ICommand? ListenCommand { get => (ICommand?)GetValue(ListenCommandProperty); set => SetValue(ListenCommandProperty, value); }
    public ICommand? PauseResumeCommand { get => (ICommand?)GetValue(PauseResumeCommandProperty); set => SetValue(PauseResumeCommandProperty, value); }
    public ICommand? StopCommand { get => (ICommand?)GetValue(StopCommandProperty); set => SetValue(StopCommandProperty, value); }
    public bool IsSpeaking { get => (bool)GetValue(IsSpeakingProperty); set => SetValue(IsSpeakingProperty, value); }
    public bool IsPaused { get => (bool)GetValue(IsPausedProperty); set => SetValue(IsPausedProperty, value); }
    public bool SpeechEnabled { get => (bool)GetValue(SpeechEnabledProperty); set => SetValue(SpeechEnabledProperty, value); }
    public double Rate { get => (double)GetValue(RateProperty); set => SetValue(RateProperty, value); }
    public IReadOnlyList<SpeechVoice>? Voices { get => (IReadOnlyList<SpeechVoice>?)GetValue(VoicesProperty); set => SetValue(VoicesProperty, value); }
    public SpeechVoice? SelectedVoice { get => (SpeechVoice?)GetValue(SelectedVoiceProperty); set => SetValue(SelectedVoiceProperty, value); }

    public SpeechControls() => InitializeComponent();
}
