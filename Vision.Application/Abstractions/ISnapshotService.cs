using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Instantanes quotidiens des scores : capture manuelle ou automatique
// (evaluation, match, connexion), un seul par joueur et par jour.
public interface ISnapshotService
{
    Task CaptureAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task CaptureAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlayerSnapshotInfo>> GetRangeAsync(Guid playerId, DateTime from, DateTime to,
        CancellationToken cancellationToken = default);
}
