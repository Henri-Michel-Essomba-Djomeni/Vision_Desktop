using Vision.Domain.Entities;
namespace Vision.Application.Abstractions;

public interface IEvaluationService
{
    Task<Evaluation> AddAsync(Evaluation evaluation);
    Task<IReadOnlyList<Evaluation>> GetHistoryAsync(Guid playerId);
}
