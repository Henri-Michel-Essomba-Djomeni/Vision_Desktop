using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

public class CareerService : ICareerService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;

    public CareerService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user)
    {
        _factory = factory;
        _user = user;
    }

    public async Task<IReadOnlyList<CareerEntry>> GetEntriesAsync(Guid playerId)
    {
        await EnsurePlayerAccessAsync(playerId);
        await using var db = await _factory.CreateDbContextAsync();
        return await db.CareerEntries.AsNoTracking().Include(e => e.Club)
            .Where(e => e.PlayerId == playerId).OrderByDescending(e => e.StartDate).ToListAsync();
    }

    public async Task<CareerEntry> AddEntryAsync(CareerEntry entry)
    {
        await EnsurePlayerAccessAsync(entry.PlayerId);
        await using var db = await _factory.CreateDbContextAsync();
        db.CareerEntries.Add(entry);
        await db.SaveChangesAsync();
        return entry;
    }

    public async Task<IReadOnlyList<Contract>> GetContractsAsync(Guid playerId)
    {
        await EnsurePlayerAccessAsync(playerId);
        AccessGuard.EnsurePermission(_user, Permission.ViewContractsFinance);
        await using var db = await _factory.CreateDbContextAsync();
        var list = await Contracts(db).Where(c => c.PlayerId == playerId)
            .OrderByDescending(c => c.EndDate).ToListAsync();
        AccessGuard.RedactContractAmounts(list, _user);
        return list;
    }

    public async Task<Contract> AddContractAsync(Contract contract)
    {
        await EnsurePlayerAccessAsync(contract.PlayerId);
        AccessGuard.EnsurePermission(_user, Permission.ViewContractsFinance);
        if (!AccessGuard.CanViewContractAmounts(_user))
            throw new UnauthorizedAccessException("Action non autorisée pour ce rôle.");
        await using var db = await _factory.CreateDbContextAsync();
        db.Contracts.Add(contract);
        await db.SaveChangesAsync();
        return contract;
    }

    public async Task<IReadOnlyList<Contract>> GetExpiringContractsAsync(int days)
    {
        AccessGuard.EnsurePermission(_user, Permission.ViewContractsFinance);
        await using var db = await _factory.CreateDbContextAsync();
        var today = DateTime.Today;
        var query = Contracts(db)
            .Where(c => c.EndDate >= today && c.EndDate <= today.AddDays(days));
        var list = await FilterByVisiblePlayers(query, db);
        list = list.OrderBy(c => c.EndDate).ToList();
        AccessGuard.RedactContractAmounts(list, _user);
        return list;
    }

    public async Task<IReadOnlyList<CareerGoal>> GetGoalsAsync(Guid playerId)
    {
        await EnsurePlayerAccessAsync(playerId);
        await using var db = await _factory.CreateDbContextAsync();
        return await db.CareerGoals.AsNoTracking()
            .Where(g => g.PlayerId == playerId)
            .OrderBy(g => g.Status).ThenBy(g => g.TargetDate).ToListAsync();
    }

    public async Task<CareerGoal> SaveGoalAsync(CareerGoal goal)
    {
        await EnsurePlayerAccessAsync(goal.PlayerId);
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

    private async Task EnsurePlayerAccessAsync(Guid playerId)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId)
                     ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);
    }

    private async Task<List<Contract>> FilterByVisiblePlayers(IQueryable<Contract> query, VisionDbContext db)
    {
        var contracts = await query.ToListAsync();
        var allowed = _user.AllowedPositions();
        if (_user.Role == Domain.Enums.UserRole.Player)
            return contracts.Where(c => c.PlayerId == _user.PlayerId).ToList();
        if (allowed.Count == Enum.GetValues<Domain.Enums.Position>().Length) return contracts;
        return contracts.Where(c => c.Player != null && allowed.Contains(c.Player.PrimaryPosition)).ToList();
    }
}
