using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public class ShortlistService : IShortlistService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;

    public ShortlistService(IDbContextFactory<VisionDbContext> factory) => _factory = factory;

    public async Task<IReadOnlyList<Shortlist>> GetAllAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Shortlists.AsNoTracking()
            .Include(s => s.Items).ThenInclude(i => i.Player)
            .OrderBy(s => s.Name)
            .ToListAsync();
    }

    public async Task<Shortlist> CreateAsync(string name)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var owner = await db.Users.OrderBy(u => u.CreatedAt).FirstAsync();
        var shortlist = new Shortlist
        {
            Name = name.Trim(),
            OwnerId = owner.Id
        };
        db.Shortlists.Add(shortlist);
        await db.SaveChangesAsync();
        return shortlist;
    }

    public async Task RenameAsync(Guid id, string name)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var shortlist = await db.Shortlists.FirstAsync(s => s.Id == id);
        shortlist.Name = name.Trim();
        await db.SaveChangesAsync();
    }

    public async Task AddPlayerAsync(Guid shortlistId, Guid playerId, string? reason)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var exists = await db.ShortlistItems.AnyAsync(i => i.ShortlistId == shortlistId && i.PlayerId == playerId);
        if (exists) return;
        db.ShortlistItems.Add(new ShortlistItem
        {
            ShortlistId = shortlistId, PlayerId = playerId, AddedAt = DateTime.UtcNow, Reason = reason
        });
        await db.SaveChangesAsync();
    }

    public async Task RemovePlayerAsync(Guid shortlistId, Guid playerId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var item = await db.ShortlistItems.FirstOrDefaultAsync(i => i.ShortlistId == shortlistId && i.PlayerId == playerId);
        if (item == null) return;
        db.ShortlistItems.Remove(item);
        await db.SaveChangesAsync();
    }
}
