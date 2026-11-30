using Vision.Domain.Entities;
namespace Vision.Application.Abstractions;

public interface IMatchStatService
{
    Task<MatchStat> AddAsync(MatchStat stat);
    Task<IReadOnlyList<MatchStat>> GetByPlayerAsync(Guid playerId);
    Task<IReadOnlyList<MatchStat>> GetAllAsync(DateTime? from, DateTime? to);
}
