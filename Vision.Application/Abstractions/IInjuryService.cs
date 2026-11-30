using Vision.Domain.Entities;
namespace Vision.Application.Abstractions;

public interface IInjuryService
{
    Task<IReadOnlyList<Injury>> GetActiveAsync(Guid? playerId = null);
    Task<IReadOnlyList<Injury>> GetHistoryAsync(Guid playerId);
    Task<Injury> AddAsync(Injury injury);
    Task MarkReturnedAsync(Guid id, DateTime date);
}
