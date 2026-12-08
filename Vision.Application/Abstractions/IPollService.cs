using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Sondages du staff sur un joueur : creation et vote reserves au staff dans
// la portee du role, resultats agreges sans jamais exposer les votants.
// Le joueur ne voit que ses sondages visibles et clos.
public interface IPollService
{
    Task<IReadOnlyList<PollInfo>> GetForPlayerAsync(Guid playerId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PollInfo>> GetVisibleForCurrentPlayerAsync(
        CancellationToken cancellationToken = default);
    Task<PollInfo> CreateAsync(PollCreateRequest request, CancellationToken cancellationToken = default);
    Task VoteAsync(Guid pollId, Guid optionId, CancellationToken cancellationToken = default);
    Task CloseAsync(Guid pollId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid pollId, CancellationToken cancellationToken = default);
}
