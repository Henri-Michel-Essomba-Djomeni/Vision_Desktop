using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public class MatchStatService : IMatchStatService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    public MatchStatService(IDbContextFactory<VisionDbContext> factory) => _factory = factory;

    public async Task<MatchStat> AddAsync(MatchStat stat)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.MatchStats.Add(stat);
        await db.SaveChangesAsync();
        return stat;
    }

    public async Task<IReadOnlyList<MatchStat>> GetByPlayerAsync(Guid playerId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await Query(db).Where(m => m.PlayerId == playerId)
            .OrderByDescending(m => m.Date).ToListAsync();
    }

    public async Task<IReadOnlyList<MatchStat>> GetAllAsync(DateTime? from, DateTime? to)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var query = Query(db).AsQueryable();
        if (from != null) query = query.Where(m => m.Date >= from.Value.Date);
        if (to != null) query = query.Where(m => m.Date <= to.Value.Date);
        return await query.OrderByDescending(m => m.Date).ToListAsync();
    }

    private static IQueryable<MatchStat> Query(VisionDbContext db) => db.MatchStats.AsNoTracking()
        .Include(m => m.Player).ThenInclude(p => p!.CurrentClub)
        .AsSplitQuery();
}
