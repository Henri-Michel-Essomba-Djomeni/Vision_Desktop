using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

public class MatchStatService : IMatchStatService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly ISnapshotService? _snapshots;

    public MatchStatService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        ISnapshotService? snapshots = null)
    {
        _factory = factory;
        _user = user;
        _snapshots = snapshots;
    }

    public async Task<MatchStat> AddAsync(MatchStat stat)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await EnsurePlayerAccessAsync(stat.PlayerId);
        await using var db = await _factory.CreateDbContextAsync();
        db.MatchStats.Add(stat);
        await db.SaveChangesAsync();
        if (_snapshots != null)
        {
            try { await _snapshots.CaptureAsync(stat.PlayerId); }
            catch (OperationCanceledException) { throw; }
            catch { /* le match est deja enregistre */ }
        }
        return stat;
    }

    public async Task<IReadOnlyList<MatchStat>> GetByPlayerAsync(Guid playerId)
    {
        await EnsurePlayerAccessAsync(playerId);
        await using var db = await _factory.CreateDbContextAsync();
        return await Query(db).Where(m => m.PlayerId == playerId)
            .OrderByDescending(m => m.Date).ToListAsync();
    }

    public async Task<IReadOnlyList<MatchStat>> GetAllAsync(DateTime? from, DateTime? to)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var query = Query(db).AsQueryable();
        if (from != null) query = query.Where(m => m.Date >= from.Value.Date);
        if (to != null) query = query.Where(m => m.Date <= to.Value.Date);
        var list = await query.OrderByDescending(m => m.Date).ToListAsync();
        return FilterVisible(list);
    }

    private async Task EnsurePlayerAccessAsync(Guid playerId)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId)
                     ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);
    }

    private IReadOnlyList<MatchStat> FilterVisible(List<MatchStat> list)
    {
        if (_user.Role == Domain.Enums.UserRole.Player)
            return list.Where(m => m.PlayerId == _user.PlayerId).ToList();
        var allowed = _user.AllowedPositions();
        if (allowed.Count == Enum.GetValues<Domain.Enums.Position>().Length) return list;
        return list.Where(m => m.Player != null && allowed.Contains(m.Player.PrimaryPosition)).ToList();
    }

    private static IQueryable<MatchStat> Query(VisionDbContext db) => db.MatchStats.AsNoTracking()
        .Include(m => m.Player).ThenInclude(p => p!.CurrentClub)
        .AsSplitQuery();
}
