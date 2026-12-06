using System.Speech.Synthesis;
using Vision.Application.Speech;

namespace Vision.Desktop.Services;

// Voix installee sur Windows (nom SAPI + culture)
public sealed record SpeechVoice(string Name, string CultureName)
{
    public string DisplayName => $"{Name} ({CultureName})";
}

// Lecture vocale des segments de justification. L'etat (lecture, pause,
// section courante) est pilote par SpeechSession, pur et testable.
public interface ISpeechService
{
    bool IsSpeaking { get; }
    bool IsPaused { get; }
    bool HasFrenchVoice { get; }
    IReadOnlyList<SpeechVoice> FrenchVoices { get; }
    SpeechVoice? SelectedVoice { get; set; }
    double Rate { get; set; }
    event EventHandler<string>? SegmentStarted;
    event EventHandler? StateChanged;
    Task SpeakAsync(IReadOnlyList<SpeechSegment> segments, CancellationToken cancellationToken = default);
    void Pause();
    void Resume();
    void Stop();
}

// Implementation System.Speech : une invite asynchrone par segment,
// les evenements SpeakStarted/SpeakCompleted pilotent le surlignage.
public sealed class SpeechService : ISpeechService
{
    private readonly SpeechSession _session = new();
    private SpeechSynthesizer? _synth;
    private readonly Queue<string> _pendingKeys = new();
    private TaskCompletionSource? _finish;
    private int _completed;
    private int _total;
    private bool _firstAnnounced;
    private SpeechVoice? _selectedVoice;
    private double _rate = 1.0;

    public bool IsSpeaking => _session.IsSpeaking;
    public bool IsPaused => _session.IsPaused;
    public bool HasFrenchVoice => FrenchVoices.Count > 0;

    public event EventHandler<string>? SegmentStarted;
    public event EventHandler? StateChanged;

    public IReadOnlyList<SpeechVoice> FrenchVoices => EnsureSynth().GetInstalledVoices()
        .Where(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "fr")
        .Select(v => new SpeechVoice(v.VoiceInfo.Name, v.VoiceInfo.Culture.Name))
        .ToList();

    public SpeechVoice? SelectedVoice
    {
        get => _selectedVoice ?? FrenchVoices.FirstOrDefault();
        set
        {
            _selectedVoice = value;
            if (_synth != null && value != null) ApplyVoice(value);
        }
    }

    // Multiplicateur de vitesse visible dans l'interface (0,5 a 2)
    public double Rate
    {
        get => _rate;
        set
        {
            _rate = Math.Clamp(value, 0.5, 2.0);
            if (_synth != null) _synth.Rate = SynthRate(_rate);
        }
    }

    public Task SpeakAsync(IReadOnlyList<SpeechSegment> segments, CancellationToken cancellationToken = default)
    {
        Stop();
        if (segments.Count == 0 || !HasFrenchVoice) return Task.CompletedTask;

        var synth = EnsureSynth();
        var voice = SelectedVoice;
        if (voice != null) ApplyVoice(voice);
        synth.Rate = SynthRate(_rate);
        synth.Volume = 100;

        if (!_session.Start(segments)) return Task.CompletedTask;
        _pendingKeys.Clear();
        foreach (var segment in segments) _pendingKeys.Enqueue(segment.SectionKey);
        _completed = 0;
        _total = segments.Count;
        _firstAnnounced = false;
        _finish = new TaskCompletionSource();
        if (cancellationToken.CanBeCanceled)
            cancellationToken.Register(() => Stop());

        foreach (var segment in segments)
        {
            var builder = new PromptBuilder();
            builder.AppendText(segment.Text);
            synth.SpeakAsync(builder);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        return _finish.Task;
    }

    public void Pause()
    {
        if (!_session.IsSpeaking) return;
        _session.Pause();
        try { _synth?.Pause(); } catch { /* syntheseur deja arrete */ }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Resume()
    {
        if (!_session.IsPaused) return;
        _session.Resume();
        try { _synth?.Resume(); } catch { /* syntheseur deja arrete */ }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        var wasActive = _session.State != SpeechSessionState.Idle;
        _session.Stop();
        _pendingKeys.Clear();
        _firstAnnounced = false;
        _completed = 0;
        _total = 0;
        if (_synth != null && wasActive)
        {
            try { _synth.Resume(); } catch { /* reprise impossible : annulation ci-dessous */ }
            try { _synth.SpeakAsyncCancelAll(); } catch { /* rien a annuler */ }
        }
        _finish?.TrySetResult();
        _finish = null;
        if (wasActive) StateChanged?.Invoke(this, EventArgs.Empty);
    }

    // Le syntheseur est cree sur le thread UI (STA) au premier usage
    private SpeechSynthesizer EnsureSynth()
    {
        if (_synth != null) return _synth;
        _synth = new SpeechSynthesizer();
        _synth.SpeakStarted += OnSpeakStarted;
        _synth.SpeakCompleted += OnSpeakCompleted;
        _synth.Rate = SynthRate(_rate);
        return _synth;
    }

    private void OnSpeakStarted(object? sender, SpeakStartedEventArgs e)
    {
        if (_pendingKeys.Count == 0) return;
        var key = _pendingKeys.Dequeue();
        if (!_firstAnnounced)
        {
            _firstAnnounced = true;
            SegmentStarted?.Invoke(this, _session.CurrentSectionKey ?? key);
            return;
        }
        SegmentStarted?.Invoke(this, _session.Advance() ?? key);
    }

    private void OnSpeakCompleted(object? sender, SpeakCompletedEventArgs e)
    {
        if (_total == 0) return; // arret manuel : evenements tardifs ignores
        _completed++;
        if (_completed < _total || _session.State == SpeechSessionState.Idle) return;

        _session.Stop();
        _total = 0;
        _finish?.TrySetResult();
        _finish = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyVoice(SpeechVoice voice)
    {
        try { _synth?.SelectVoice(voice.Name); }
        catch { /* voix supprimee entre temps : la voix par defaut reste utilisee */ }
    }

    private static int SynthRate(double multiplier) =>
        Math.Clamp((int)Math.Round((multiplier - 1.0) * 10), -10, 10);
}
