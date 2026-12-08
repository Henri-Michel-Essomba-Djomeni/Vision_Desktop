using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Activite quotidienne d'un joueur sur une periode (matchs, evaluations,
// variation de niveau) pour le calendrier d'activite du portail
public interface IActivityService
{
    Task<ActivityRangeInfo> GetRangeAsync(Guid playerId, DateTime from, DateTime to,
        CancellationToken cancellationToken = default);
}
