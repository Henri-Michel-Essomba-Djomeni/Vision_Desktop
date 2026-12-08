using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Strategies et seances d'entrainement : creation gardee par role et portee
// dans le service, notifications aux joueurs concernes a la creation
public interface ITacticsService
{
    Task<IReadOnlyList<StrategyInfo>> GetStrategiesAsync(CancellationToken cancellationToken = default);
    Task<StrategyInfo> CreateStrategyAsync(StrategyCreateRequest request,
        CancellationToken cancellationToken = default);
    Task<StrategyInfo> PublishStrategyAsync(Guid strategyId, CancellationToken cancellationToken = default);
    Task DeleteStrategyAsync(Guid strategyId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TrainingSessionInfo>> GetSessionsAsync(DateTime from, DateTime to,
        CancellationToken cancellationToken = default);
    Task<TrainingSessionInfo> CreateSessionAsync(TrainingSessionCreateRequest request,
        CancellationToken cancellationToken = default);
}
