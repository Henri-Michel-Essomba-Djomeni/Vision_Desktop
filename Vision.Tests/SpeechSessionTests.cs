using FluentAssertions;
using Vision.Application.Speech;
using Xunit;

namespace Vision.Tests;

// Logique d'etat de la lecture pilotee par un faux service vocal :
// lecture, pause, reprise, arret et changement d'ecran.
public sealed class SpeechSessionTests
{
    private static SpeechSegment[] Segments() =>
    [
        new("Summary", "Score global."),
        new("Strengths", "Vitesse."),
        new("Conclusion", "Recommandation.")
    ];

    [Fact]
    public void Start_Pause_Resume_Stop()
    {
        var fake = new FakeSpeechService();

        fake.Start(Segments()).Should().BeTrue();
        fake.Session.State.Should().Be(SpeechSessionState.Speaking);
        fake.Session.CurrentSectionKey.Should().Be("Summary");
        fake.StartedKeys.Should().Equal("Summary");

        fake.Pause();
        fake.Session.State.Should().Be(SpeechSessionState.Paused);
        fake.Session.IsSpeaking.Should().BeFalse();

        fake.Resume();
        fake.Session.State.Should().Be(SpeechSessionState.Speaking);

        fake.Stop();
        fake.Session.State.Should().Be(SpeechSessionState.Idle);
        fake.Session.CurrentSectionKey.Should().BeNull();
    }

    [Fact]
    public void Advance_WalksEverySegment_ThenIdle()
    {
        var fake = new FakeSpeechService();
        fake.Start(Segments());

        fake.Advance();
        fake.Session.CurrentSectionKey.Should().Be("Strengths");

        fake.Advance();
        fake.Session.CurrentSectionKey.Should().Be("Conclusion");

        fake.Advance();
        fake.Session.State.Should().Be(SpeechSessionState.Idle);
        fake.StartedKeys.Should().Equal("Summary", "Strengths", "Conclusion");
    }

    [Fact]
    public void ScreenChange_StopsTheReading()
    {
        var fake = new FakeSpeechService();
        fake.Start(Segments());
        fake.Advance();

        fake.OnScreenChanged();

        fake.Session.State.Should().Be(SpeechSessionState.Idle);
        fake.Session.CurrentSectionKey.Should().BeNull();
    }

    [Fact]
    public void EmptyStart_StaysIdle_AndPauseResumeAreNoOps()
    {
        var fake = new FakeSpeechService();

        fake.Start([]).Should().BeFalse();
        fake.Session.State.Should().Be(SpeechSessionState.Idle);

        fake.Pause();
        fake.Resume();
        fake.Session.State.Should().Be(SpeechSessionState.Idle);
    }

    [Fact]
    public void Pause_DoesNotAdvance()
    {
        var fake = new FakeSpeechService();
        fake.Start(Segments());
        fake.Pause();

        fake.Advance();

        fake.Session.CurrentSectionKey.Should().Be("Summary");
        fake.StartedKeys.Should().Equal("Summary");
    }

    // Faux service : rejoue les evenements du syntheseur reel sur SpeechSession
    private sealed class FakeSpeechService
    {
        public SpeechSession Session { get; } = new();
        public List<string> StartedKeys { get; } = [];

        public bool Start(IReadOnlyList<SpeechSegment> segments)
        {
            if (!Session.Start(segments)) return false;
            StartedKeys.Add(Session.CurrentSectionKey!);
            return true;
        }

        public void Advance()
        {
            var key = Session.Advance();
            if (key != null) StartedKeys.Add(key);
        }

        public void Pause() => Session.Pause();
        public void Resume() => Session.Resume();
        public void Stop() => Session.Stop();
        public void OnScreenChanged() => Session.OnScreenChanged();
    }
}
