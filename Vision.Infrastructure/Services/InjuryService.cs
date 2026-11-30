using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public class InjuryService : IInjuryService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    public InjuryService(IDbContextFactory<VisionDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<Injury>> GetActiveAsync(Guid? playerId = null)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var today = DateTime.Today;
        var query = db.Injuries.AsNoTracking().Include(i => i.Player).AsSplitQuery()
            .Where(i => i.ActualReturn == null || i.ActualReturn > today);
        if (playerId != null) query = query.Where(i => i.PlayerId == playerId.Value);
        return await query.OrderByDescending(i => i.StartDate).ToListAsync();
    }

    public async Task<IReadOnlyList<Injury>> GetHistoryAsync(Guid playerId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Injuries.AsNoTracking().Include(i => i.Player).AsSplitQuery()
            .Where(i => i.PlayerId == playerId).OrderByDescending(i => i.StartDate).ToListAsync();
    }

    public async Task<Injury> AddAsync(Injury injury)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.Injuries.Add(injury);
        await db.SaveChangesAsync();
        return injury;
    }

    public async Task MarkReturnedAsync(Guid id, DateTime date)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var injury = await db.Injuries.FirstAsync(i => i.Id == id);
        injury.ActualReturn = date.Date;
        await db.SaveChangesAsync();
    }
}
