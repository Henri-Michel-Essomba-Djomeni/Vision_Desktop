using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

public class InjuryService : IInjuryService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;

    public InjuryService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user)
    {
        _factory = factory;
        _user = user;
    }

    public async Task<IReadOnlyList<Injury>> GetActiveAsync(Guid? playerId = null)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var today = DateTime.Today;
        var query = db.Injuries.AsNoTracking().Include(i => i.Player).AsSplitQuery()
            .Where(i => i.ActualReturn == null || i.ActualReturn > today);
        if (playerId != null)
        {
            await EnsurePlayerAccessAsync(db, playerId.Value);
            query = query.Where(i => i.PlayerId == playerId.Value);
        }
        var list = await query.OrderByDescending(i => i.StartDate).ToListAsync();
        return FilterVisible(list);
    }

    public async Task<IReadOnlyList<Injury>> GetHistoryAsync(Guid playerId)
    {
        await EnsurePlayerAccessAsyncById(playerId);
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Injuries.AsNoTracking().Include(i => i.Player).AsSplitQuery()
            .Where(i => i.PlayerId == playerId).OrderByDescending(i => i.StartDate).ToListAsync();
    }

    public async Task<Injury> AddAsync(Injury injury)
    {
        AccessGuard.EnsurePermission(_user, Permission.EditMedical);
        await EnsurePlayerAccessAsyncById(injury.PlayerId);
        await using var db = await _factory.CreateDbContextAsync();
        db.Injuries.Add(injury);
        await db.SaveChangesAsync();
        return injury;
    }

    public async Task MarkReturnedAsync(Guid id, DateTime date)
    {
        AccessGuard.EnsurePermission(_user, Permission.EditMedical);
        await using var db = await _factory.CreateDbContextAsync();
        var injury = await db.Injuries.Include(i => i.Player).FirstAsync(i => i.Id == id);
        if (injury.Player != null) AccessGuard.EnsureCanViewPlayer(_user, injury.Player);
        injury.ActualReturn = date.Date;
        await db.SaveChangesAsync();
    }

    private async Task EnsurePlayerAccessAsyncById(Guid playerId)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        await EnsurePlayerAccessAsync(db, playerId);
    }

    private async Task EnsurePlayerAccessAsync(VisionDbContext db, Guid playerId)
    {
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId)
                     ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);
    }

    private IReadOnlyList<Injury> FilterVisible(List<Injury> list)
    {
        if (_user.Role == Domain.Enums.UserRole.Player)
            return list.Where(i => i.PlayerId == _user.PlayerId).ToList();
        var allowed = _user.AllowedPositions();
        if (allowed.Count == Enum.GetValues<Domain.Enums.Position>().Length) return list;
        return list.Where(i => i.Player != null && allowed.Contains(i.Player.PrimaryPosition)).ToList();
    }
}
