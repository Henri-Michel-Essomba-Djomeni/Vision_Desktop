using System.Globalization;
using Vision.Application.Models;
using Vision.Domain.Enums;

namespace Vision.Application.Video;

public interface IVideoStatsCalculator
{
    VideoStats Compute(IReadOnlyList<VideoMarkerInfo> markers);
}

// Statistiques pures des marqueurs : comptes par type, ratio positif/erreur,
// part positive et chronologie triee (deteriministe).
public sealed class VideoStatsCalculator : IVideoStatsCalculator
{
    private static readonly HashSet<VideoMarkerType> PositiveTypes =
    [
        VideoMarkerType.Dribble, VideoMarkerType.Pass, VideoMarkerType.Shot,
        VideoMarkerType.Defense, VideoMarkerType.Goal
    ];

    public VideoStats Compute(IReadOnlyList<VideoMarkerInfo> markers)
    {
        var counts = Enum.GetValues<VideoMarkerType>().ToDictionary(t => t, _ => 0);
        var positive = 0;
        var negative = 0;
        foreach (var marker in markers)
        {
            counts[marker.Type]++;
            if (PositiveTypes.Contains(marker.Type)) positive++;
            else if (marker.Type == VideoMarkerType.Mistake) negative++;
        }

        var total = positive + negative;
        var chronology = markers
            .OrderBy(m => m.TimeSec)
            .ThenBy(m => m.Type)
            .ThenBy(m => m.Id)
            .ToList();

        return new VideoStats(
            counts,
            positive,
            negative,
            total == 0 ? 0 : (double)positive / total,
            chronology);
    }
}
