using Vision.Domain.Entities;
namespace Vision.Application.Abstractions;

public interface ICareerService
{
    Task<IReadOnlyList<CareerEntry>> GetEntriesAsync(Guid playerId);
    Task<CareerEntry> AddEntryAsync(CareerEntry entry);
    Task<IReadOnlyList<Contract>> GetContractsAsync(Guid playerId);
    Task<Contract> AddContractAsync(Contract contract);
    Task<IReadOnlyList<Contract>> GetExpiringContractsAsync(int days);
    Task<IReadOnlyList<CareerGoal>> GetGoalsAsync(Guid playerId);
    Task<CareerGoal> SaveGoalAsync(CareerGoal goal);
}
