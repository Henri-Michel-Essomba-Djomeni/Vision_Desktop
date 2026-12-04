using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

public class PlayerService : IPlayerService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly ICurrentUserContext _user;
    private readonly IAuditLogService _audit;

    public PlayerService(IDbContextFactory<VisionDbContext> factory, IScoringEngine engine, ISettingsService settings,
        ICurrentUserContext user, IAuditLogService audit)
    {
        _factory = factory;
        _engine = engine;
        _settings = settings;
        _user = user;
        _audit = audit;
    }

    // Donnees necessaires au scoring
    private static IQueryable<Player> ForScoring(VisionDbContext db) => db.Players.AsNoTracking()
        .Include(p => p.CurrentClub)
        .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
        .Include(p => p.MatchStats)
        .Include(p => p.Injuries)
        .AsSplitQuery();

    private static IQueryable<Player> Full(VisionDbContext db) => ForScoring(db)
        .Include(p => p.Contracts).ThenInclude(c => c.Club)
        .Include(p => p.CareerEntries).ThenInclude(c => c.Club)
        .Include(p => p.Goals)
        .Include(p => p.Notes);

    public async Task<IReadOnlyList<PlayerListItem>> GetListAsync(PlayerFilter filter)
    {
        AccessGuard.EnsureAuthenticated(_user);
        var config = await _settings.GetConfigAsync();
        await using var db = await _factory.CreateDbContextAsync();
        var players = await AccessGuard.FilterPlayers(ForScoring(db), _user).ToListAsync();
        var today = DateTime.Today;
        var scored = ScoringInputBuilder.ScoreAll(players, _engine, config, today);

        var items = scored.Select(s => new PlayerListItem(s.Player.Id, s.Player.FullName, s.Player.Age(today),
            s.Player.PrimaryPosition, s.Player.CurrentClub?.Name ?? "Sans club", s.Player.PreferredFoot,
            s.Score.TalentScore, s.Score.Profile, s.Player.Status));

        // Les archives n'apparaissent que si on filtre explicitement dessus
        items = filter.Status == null ? items.Where(i => i.Status != PlayerStatus.Archived)
                                      : items.Where(i => i.Status == filter.Status);

        var text = (filter.SearchText ?? "").Trim();
        if (text.Length > 0)
            items = items.Where(i => i.FullName.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                                     || i.ClubName.Contains(text, StringComparison.CurrentCultureIgnoreCase));
        if (filter.Position != null) items = items.Where(i => i.Position == filter.Position);
        if (filter.MinAge != null) items = items.Where(i => i.Age >= filter.MinAge);
        if (filter.MaxAge != null) items = items.Where(i => i.Age <= filter.MaxAge);
        if (filter.ClubId != null)
        {
            var clubName = players.FirstOrDefault(p => p.CurrentClubId == filter.ClubId)?.CurrentClub?.Name;
            items = items.Where(i => i.ClubName == clubName);
        }

        Func<PlayerListItem, object> key = filter.SortBy switch
        {
            PlayerSortBy.Name => i => i.FullName,
            PlayerSortBy.Age => i => i.Age,
            PlayerSortBy.Position => i => (int)i.Position,
            _ => i => i.TalentScore
        };
        var sorted = filter.Descending ? items.OrderByDescending(key) : items.OrderBy(key);
        return sorted.ToList();
    }

    public async Task<Player?> GetByIdAsync(Guid id)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var player = await Full(db).FirstOrDefaultAsync(p => p.Id == id);
        if (player == null) return null;
        if (!AccessGuard.CanViewPlayer(_user, player))
            throw new UnauthorizedAccessException("Accès refusé à ce joueur.");
        AccessGuard.RedactContractAmounts(player.Contracts, _user);
        return player;
    }

    public async Task<PlayerProfileData?> GetProfileAsync(Guid id)
    {
        AccessGuard.EnsureAuthenticated(_user);
        var config = await _settings.GetConfigAsync();
        await using var db = await _factory.CreateDbContextAsync();
        var player = await Full(db).FirstOrDefaultAsync(p => p.Id == id);
        if (player == null) return null;
        if (!AccessGuard.CanViewPlayer(_user, player))
            throw new UnauthorizedAccessException("Accès refusé à ce joueur.");

        var today = DateTime.Today;
        var visible = await AccessGuard.FilterPlayers(ForScoring(db), _user).ToListAsync();
        var peers = ScoringInputBuilder.PeerAverages(visible, today);
        var input = ScoringInputBuilder.Build(player, today, peers.GetValueOrDefault(player.PrimaryPosition));
        var contract = player.Contracts.OrderByDescending(c => c.EndDate).FirstOrDefault();
        var canSeeContract = AccessGuard.CanViewContracts(_user);

        return new PlayerProfileData
        {
            Player = player,
            Score = _engine.Compute(input, config),
            ClubName = player.CurrentClub?.Name ?? "Sans club",
            ContractEnd = canSeeContract ? contract?.EndDate : null,
            Attributes = CurrentAbilityCalculator.AttributeProfile(input.Evaluations)
        };
    }

    public async Task<Player> CreateAsync(Player player)
    {
        AccessGuard.EnsurePermission(_user, Permission.ViewAllPlayers);
        if (_user.Role == UserRole.Player)
            throw new UnauthorizedAccessException("Action non autorisée pour ce rôle.");
        await using var db = await _factory.CreateDbContextAsync();
        db.Players.Add(player);
        await db.SaveChangesAsync();
        await _audit.LogAsync(_user.UserId, "CreatePlayer", "Player", player.Id.ToString());
        return player;
    }

    public async Task UpdateAsync(Player player)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (_user.Role == UserRole.Player)
            throw new UnauthorizedAccessException("Action non autorisée pour ce rôle.");
        await using var db = await _factory.CreateDbContextAsync();
        var existing = await db.Players.FirstAsync(p => p.Id == player.Id);
        AccessGuard.EnsureCanViewPlayer(_user, existing);
        existing.FirstName = player.FirstName;
        existing.LastName = player.LastName;
        existing.DateOfBirth = player.DateOfBirth;
        existing.Nationality = player.Nationality;
        existing.HeightCm = player.HeightCm;
        existing.WeightKg = player.WeightKg;
        existing.PreferredFoot = player.PreferredFoot;
        existing.PrimaryPosition = player.PrimaryPosition;
        existing.SecondaryPosition = player.SecondaryPosition;
        existing.CurrentClubId = player.CurrentClubId;
        existing.Status = player.Status;
        await db.SaveChangesAsync();
        await _audit.LogAsync(_user.UserId, "UpdatePlayer", "Player", player.Id.ToString());
    }

    public async Task ArchiveAsync(Guid id)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (_user.Role == UserRole.Player)
            throw new UnauthorizedAccessException("Action non autorisée pour ce rôle.");
        await using var db = await _factory.CreateDbContextAsync();
        var p = await db.Players.FirstAsync(x => x.Id == id);
        AccessGuard.EnsureCanViewPlayer(_user, p);
        p.Status = PlayerStatus.Archived;
        await db.SaveChangesAsync();
        await _audit.LogAsync(_user.UserId, "UpdatePlayer", "Player", p.Id.ToString());
    }

    public async Task<PlayerScoringInput> BuildScoringInputAsync(Guid playerId, DateTime asOf)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var all = await AccessGuard.FilterPlayers(ForScoring(db), _user).ToListAsync();
        var player = all.FirstOrDefault(p => p.Id == playerId)
                     ?? throw new UnauthorizedAccessException("Accès refusé à ce joueur.");
        var peers = ScoringInputBuilder.PeerAverages(all, asOf);
        return ScoringInputBuilder.Build(player, asOf, peers.GetValueOrDefault(player.PrimaryPosition));
    }

    public async Task<IReadOnlyList<Club>> GetClubsAsync()
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Clubs.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
    }
}
