using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public class CareerService : ICareerService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    public CareerService(IDbContextFactory<VisionDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<CareerEntry>> GetEntriesAsync(Guid playerId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.CareerEntries.AsNoTracking().Include(e => e.Club)
            .Where(e => e.PlayerId == playerId).OrderByDescending(e => e.StartDate).ToListAsync();
    }

    public async Task<CareerEntry> AddEntryAsync(CareerEntry entry)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.CareerEntries.Add(entry);
        await db.SaveChangesAsync();
        return entry;
    }

    public async Task<IReadOnlyList<Contract>> GetContractsAsync(Guid playerId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await Contracts(db).Where(c => c.PlayerId == playerId)
            .OrderByDescending(c => c.EndDate).ToListAsync();
    }

    public async Task<Contract> AddContractAsync(Contract contract)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.Contracts.Add(contract);
        await db.SaveChangesAsync();
        return contract;
    }

    public async Task<IReadOnlyList<Contract>> GetExpiringContractsAsync(int days)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var today = DateTime.Today;
        return await Contracts(db)
            .Where(c => c.EndDate >= today && c.EndDate <= today.AddDays(days))
            .OrderBy(c => c.EndDate).ToListAsync();
    }

    public async Task<IReadOnlyList<CareerGoal>> GetGoalsAsync(Guid playerId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.CareerGoals.AsNoTracking()
            .Where(g => g.PlayerId == playerId)
            .OrderBy(g => g.Status).ThenBy(g => g.TargetDate).ToListAsync();
    }

    public async Task<CareerGoal> SaveGoalAsync(CareerGoal goal)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var existing = await db.CareerGoals.FirstOrDefaultAsync(g => g.Id == goal.Id);
        if (existing == null)
        {
            db.CareerGoals.Add(goal);
        }
        else
        {
            existing.Title = goal.Title;
            existing.Category = goal.Category;
            existing.TargetDate = goal.TargetDate;
            existing.Progress = goal.Progress;
            existing.Status = goal.Status;
            goal = existing;
        }
        await db.SaveChangesAsync();
        return goal;
    }

    private static IQueryable<Contract> Contracts(VisionDbContext db) => db.Contracts.AsNoTracking()
        .Include(c => c.Club).Include(c => c.Player).AsSplitQuery();
}
