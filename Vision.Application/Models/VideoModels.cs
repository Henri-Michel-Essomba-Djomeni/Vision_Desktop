using Vision.Domain.Enums;

namespace Vision.Application.Models;

// Vue liste d'un clip (miniature et nombre de marqueurs inclus)
public sealed record VideoListItem(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    string Title,
    string FilePath,
    string? ThumbnailPath,
    double DurationSec,
    DateTime RecordedAt,
    VideoSource Source,
    bool IsBestMoment,
    int MarkerCount,
    bool VisibleToPlayer = false);

// Repere d'un clip, renvoye a l'interface (chronologie triee par le service)
public sealed record VideoMarkerInfo(
    Guid Id,
    Guid ClipId,
    double TimeSec,
    VideoMarkerType Type,
    string? Note);

// Demande d'import : le consentement est obligatoire, la note est
// obligatoire pour un joueur mineur (validee dans VideoService)
public sealed record ImportVideoRequest(
    Guid PlayerId,
    string SourcePath,
    string Title,
    DateTime RecordedAt,
    bool ConsentConfirmed,
    string? ConsentNote);

// Statistiques derivees des marqueurs d'un clip
public sealed record VideoStats(
    IReadOnlyDictionary<VideoMarkerType, int> CountsByType,
    int PositiveCount,
    int NegativeCount,
    double PositiveShare,
    IReadOnlyList<VideoMarkerInfo> Chronology)
{
    // Ratio actions positives / erreurs ; null si aucune des deux categories
    public double? Ratio => NegativeCount > 0
        ? (double)PositiveCount / NegativeCount
        : PositiveCount > 0 ? PositiveCount : null;
}
