using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Video;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

// PromptBuilder (anonyme, marker-aware) et FrameSelector (max 20 tries sans doublon)
public sealed class VideoAnalysisPromptAndFramesTests
{
    [Fact]
    public void Prompt_ContainsPositionAgeAndMarkers_ButNoIdentity()
    {
        var context = new AiClipContext("Ailier", 19,
        [
            new VideoMarkerInfo(Guid.NewGuid(), Guid.NewGuid(), 12.4, VideoMarkerType.Dribble, null),
            new VideoMarkerInfo(Guid.NewGuid(), Guid.NewGuid(), 40, VideoMarkerType.Goal, null)
        ]);

        var (system, user) = VideoAnalysisPromptBuilder.Build(context);

        system.Should().Contain("n'invente aucune statistique");
        system.Should().Contain("Décris uniquement ce qui est visible");
        system.Should().Contain("JSON strict");
        user.Should().Contain("Ailier");
        user.Should().Contain("19 ans");
        user.Should().Contain("Dribble");
        user.Should().Contain("But");
        // Le contexte ne porte aucun champ d'identite : rien a fuiter
        user.Should().NotContain("Testnom").And.NotContain("Testclub");
    }

    [Fact]
    public void Prompt_WithoutMarkers_SaysSo()
    {
        var (_, user) = VideoAnalysisPromptBuilder.Build(new AiClipContext("Gardien", 24, []));
        user.Should().Contain("Aucun marqueur");
    }

    [Fact]
    public void FrameSelector_MaxTwentySortedWithoutDuplicates()
    {
        var markers = Enumerable.Range(0, 30).Select(i => (double)(i * 20)).ToList();
        var frames = FrameSelector.Select(600, markers, intervalSec: 4);

        frames.Should().HaveCount(20);
        frames.Should().BeInAscendingOrder();
        frames.Distinct().Should().HaveCount(20);
        frames.Should().AllSatisfy(f => f.Should().BeInRange(0, 600));
    }

    [Fact]
    public void FrameSelector_IncludesMarkerNeighbourhoods()
    {
        var frames = FrameSelector.Select(120, [30], intervalSec: 60);

        frames.Should().Contain(29).And.Contain(30).And.Contain(31);
    }

    [Fact]
    public void FrameSelector_ShortClip_StaysWithinDuration()
    {
        var frames = FrameSelector.Select(3, [1.5], intervalSec: 4);

        frames.Should().NotBeEmpty();
        frames.Should().AllSatisfy(f => f.Should().BeInRange(0, 3));
        frames.Distinct().Should().HaveCount(frames.Count);
    }

    [Fact]
    public void FrameSelector_NoDuration_UsesMarkersOnly()
    {
        var frames = FrameSelector.Select(0, [10, 50], intervalSec: 4);
        frames.Should().Contain(10).And.Contain(50);
    }

    [Fact]
    public void ExtractFrameArgs_ScaleAndQuality()
    {
        var args = FfmpegArgsBuilder.BuildExtractFrameArgs(@"C:\a b\v.mp4", @"C:\a b\f.jpg", 12.5);
        args.Should().Contain("-ss 12.5");
        args.Should().Contain("scale='min(1024,iw)':-2");
        args.Should().Contain("-q:v 5");
        args.Should().Contain("\"C:\\a b\\v.mp4\"");
    }
}
