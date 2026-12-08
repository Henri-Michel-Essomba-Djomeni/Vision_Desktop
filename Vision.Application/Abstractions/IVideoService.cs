using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Module video : import soumis au consentement, marqueurs, decoupe,
// meilleur moment et suppression. Permissions verifiees dans l'implementation.
public interface IVideoService
{
    Task<IReadOnlyList<VideoListItem>> ListForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VideoListItem>> ListAllAsync(CancellationToken cancellationToken = default);
    Task<VideoListItem?> GetAsync(Guid clipId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VideoMarkerInfo>> GetMarkersAsync(Guid clipId, CancellationToken cancellationToken = default);

    Task<Guid> ImportAsync(ImportVideoRequest request, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
    Task<Guid> CutAsync(Guid clipId, double startSec, double endSec, string? title = null,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default);
    Task ConvertToMp4Async(Guid clipId, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
    Task SetBestMomentAsync(Guid clipId, bool isBest, CancellationToken cancellationToken = default);
    // Visibilite dans l'espace du joueur (staff uniquement)
    Task SetVisibleToPlayerAsync(Guid clipId, bool visible, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid clipId, CancellationToken cancellationToken = default);

    Task<Guid> AddMarkerAsync(Guid clipId, double timeSec, Vision.Domain.Enums.VideoMarkerType type,
        string? note = null, CancellationToken cancellationToken = default);
    Task UpdateMarkerAsync(Guid markerId, Vision.Domain.Enums.VideoMarkerType type, string? note,
        CancellationToken cancellationToken = default);
    Task DeleteMarkerAsync(Guid markerId, CancellationToken cancellationToken = default);
}
