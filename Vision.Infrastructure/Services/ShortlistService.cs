using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

public class ShortlistService : IShortlistService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;

    public ShortlistService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user)
    {
        _factory = factory;
        _user = user;
    }

    public async Task<IReadOnlyList<Shortlist>> GetAllAsync()
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var lists = await db.Shortlists.AsNoTracking()
            .Include(s => s.Items).ThenInclude(i => i.Player)
            .OrderBy(s => s.Name)
            .ToListAsync();

        var allowed = _user.AllowedPositions();
        var allPositions = allowed.Count == Enum.GetValues<Domain.Enums.Position>().Length;
        foreach (var list in lists)
        {
            list.Items = _user.Role == Domain.Enums.UserRole.Player
                ? list.Items.Where(i => i.PlayerId == _user.PlayerId).ToList()
                : allPositions
                    ? list.Items
                    : list.Items.Where(i => i.Player != null && allowed.Contains(i.Player.PrimaryPosition)).ToList();
        }
        return lists;
    }

    public async Task<Shortlist> CreateAsync(string name)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var ownerId = _user.UserId != Guid.Empty
            ? _user.UserId
            : (await db.Users.OrderBy(u => u.CreatedAt).FirstAsync()).Id;
        var shortlist = new Shortlist
        {
            Name = name.Trim(),
            OwnerId = ownerId
        };
        db.Shortlists.Add(shortlist);
        await db.SaveChangesAsync();
        return shortlist;
    }

    public async Task RenameAsync(Guid id, string name)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var shortlist = await db.Shortlists.FirstAsync(s => s.Id == id);
        shortlist.Name = name.Trim();
        await db.SaveChangesAsync();
    }

    public async Task AddPlayerAsync(Guid shortlistId, Guid playerId, string? reason)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await EnsurePlayerAccessAsync(playerId);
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
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var item = await db.ShortlistItems.FirstOrDefaultAsync(i => i.ShortlistId == shortlistId && i.PlayerId == playerId);
        if (item == null) return;
        db.ShortlistItems.Remove(item);
        await db.SaveChangesAsync();
    }

    private async Task EnsurePlayerAccessAsync(Guid playerId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId)
                     ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);
    }
}
