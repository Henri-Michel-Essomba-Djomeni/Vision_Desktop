namespace Vision.Application.Speech;

public enum SpeechSessionState { Idle, Speaking, Paused }

// Machine a etats pure de la lecture vocale (testable sans syntheseur) :
// le service Desktop la pilote depuis les evenements du SpeechSynthesizer.
public sealed class SpeechSession
{
    private IReadOnlyList<SpeechSegment> _segments = Array.Empty<SpeechSegment>();
    private int _index = -1;

    public SpeechSessionState State { get; private set; } = SpeechSessionState.Idle;
    public bool IsSpeaking => State == SpeechSessionState.Speaking;
    public bool IsPaused => State == SpeechSessionState.Paused;

    public string? CurrentSectionKey =>
        State == SpeechSessionState.Idle || _index < 0 || _index >= _segments.Count
            ? null
            : _segments[_index].SectionKey;

    // Demarre la lecture ; faux si aucun segment a lire
    public bool Start(IReadOnlyList<SpeechSegment> segments)
    {
        _segments = segments ?? Array.Empty<SpeechSegment>();
        if (_segments.Count == 0)
        {
            Stop();
            return false;
        }
        State = SpeechSessionState.Speaking;
        _index = 0;
        return true;
    }

    // Passe au segment suivant ; null quand la lecture est terminee ou en pause
    public string? Advance()
    {
        if (State != SpeechSessionState.Speaking) return null;
        _index++;
        if (_index >= _segments.Count)
        {
            Stop();
            return null;
        }
        return CurrentSectionKey;
    }

    public void Pause()
    {
        if (State == SpeechSessionState.Speaking) State = SpeechSessionState.Paused;
    }

    public void Resume()
    {
        if (State == SpeechSessionState.Paused) State = SpeechSessionState.Speaking;
    }

    public void Stop()
    {
        State = SpeechSessionState.Idle;
        _index = -1;
        _segments = Array.Empty<SpeechSegment>();
    }

    // Changement d'ecran : la lecture s'arrete toujours
    public void OnScreenChanged() => Stop();
}
