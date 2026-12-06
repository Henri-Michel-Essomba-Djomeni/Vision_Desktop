using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Video;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

// Statistiques pures des marqueurs et construction des arguments FFmpeg
public sealed class VideoStatsAndArgsTests
{
    private static VideoMarkerInfo Marker(double time, VideoMarkerType type) =>
        new(Guid.NewGuid(), Guid.NewGuid(), time, type, null);

    [Fact]
    public void Counts_PositiveNegativeAndShare()
    {
        var stats = new VideoStatsCalculator().Compute(
        [
            Marker(30, VideoMarkerType.Dribble),
            Marker(10, VideoMarkerType.Pass),
            Marker(20, VideoMarkerType.Goal),
            Marker(40, VideoMarkerType.Mistake),
            Marker(15, VideoMarkerType.Note)
        ]);

        stats.CountsByType[VideoMarkerType.Dribble].Should().Be(1);
        stats.CountsByType[VideoMarkerType.Note].Should().Be(1);
        stats.PositiveCount.Should().Be(3);
        stats.NegativeCount.Should().Be(1);
        stats.Ratio.Should().BeApproximately(3.0, 0.001);
        stats.PositiveShare.Should().BeApproximately(0.75, 0.001);
    }

    [Fact]
    public void Chronology_IsSortedByTime()
    {
        var stats = new VideoStatsCalculator().Compute(
        [
            Marker(42, VideoMarkerType.Shot),
            Marker(3, VideoMarkerType.Pass),
            Marker(17, VideoMarkerType.Defense)
        ]);

        stats.Chronology.Select(m => m.TimeSec).Should().Equal(3, 17, 42);
    }

    [Fact]
    public void EmptyMarkers_GiveZeroStats()
    {
        var stats = new VideoStatsCalculator().Compute([]);

        stats.TotalOrZero().Should().Be(0);
        stats.PositiveShare.Should().Be(0);
        stats.Ratio.Should().BeNull();
        stats.Chronology.Should().BeEmpty();
    }

    [Fact]
    public void CutArgs_ReencodeWithQuotedPaths()
    {
        var args = FfmpegArgsBuilder.BuildCutArgs(@"C:\mes videos\match 1.mp4", @"C:\sortie\extrait.mp4", 12.5, 47.25);

        args.Should().Contain("-ss 12.5");
        args.Should().Contain("-t 34.75");
        args.Should().Contain("-c:v libx264");
        args.Should().Contain("-c:a aac");
        args.Should().Contain("\"C:\\mes videos\\match 1.mp4\"");
        args.Should().Contain("\"C:\\sortie\\extrait.mp4\"");
    }

    [Fact]
    public void ThumbnailAndProbeArgs_AreQuoted()
    {
        FfmpegArgsBuilder.BuildThumbnailArgs(@"C:\a b\v.mp4", @"C:\a b\t.jpg", 3)
            .Should().Contain("-ss 3").And.Contain("-frames:v 1").And.Contain("\"C:\\a b\\v.mp4\"");

        FfmpegArgsBuilder.BuildProbeArgs(@"C:\a b\v.mp4")
            .Should().Contain("format=duration").And.Contain("\"C:\\a b\\v.mp4\"");
    }

    [Fact]
    public void ConvertArgs_AndFmt_IsInvariant()
    {
        FfmpegArgsBuilder.BuildConvertArgs(@"C:\x\a.mov", @"C:\x\a.mp4")
            .Should().Contain("-c:v libx264").And.Contain("-c:a aac");

        FfmpegArgsBuilder.Fmt(12.5).Should().Be("12.5");
        FfmpegArgsBuilder.Fmt(3).Should().Be("3");
        FfmpegArgsBuilder.Quote(@"C:\a""b.mp4").Should().Be("\"C:\\a\\\"b.mp4\"");
    }
}

// Petit helper local pour lire le total dans le test ci-dessus
internal static class VideoStatsTestExtensions
{
    public static int TotalOrZero(this VideoStats stats) => stats.CountsByType.Values.Sum();
}
