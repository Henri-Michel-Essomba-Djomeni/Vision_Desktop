using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Instantanes quotidiens : capture ecrasee le jour meme (un par joueur et par jour),
// portee appliquee comme les autres lectures de joueurs.
public sealed class SnapshotService : ISnapshotService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;

    public SnapshotService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IScoringEngine engine, ISettingsService settings)
    {
        _factory = factory;
        _user = user;
        _engine = engine;
        _settings = settings;
    }

    public async Task CaptureAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await LoadPlayerAsync(db, playerId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, player);

        var visible = await LoadVisiblePlayersAsync(db, cancellationToken);
        var peers = ScoringInputBuilder.PeerAverages(visible, DateTime.Today);
        var config = await _settings.GetConfigAsync();
        var score = _engine.Compute(
            ScoringInputBuilder.Build(player, DateTime.Today, peers.GetValueOrDefault(player.PrimaryPosition)),
            config);
        Upsert(db, player.Id, DateTime.Today, score);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task CaptureAllAsync(CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var players = await LoadVisiblePlayersAsync(db, cancellationToken);
        if (players.Count == 0) return;

        var today = DateTime.Today;
        var peers = ScoringInputBuilder.PeerAverages(players, today);
        var config = await _settings.GetConfigAsync();
        foreach (var player in players)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var score = _engine.Compute(
                ScoringInputBuilder.Build(player, today, peers.GetValueOrDefault(player.PrimaryPosition)),
                config);
            Upsert(db, player.Id, today, score);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlayerSnapshotInfo>> GetRangeAsync(Guid playerId, DateTime from, DateTime to,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await db.Players.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == playerId, cancellationToken)
            ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);

        return await db.PlayerSnapshots.AsNoTracking()
            .Where(s => s.PlayerId == playerId && s.Date >= from.Date && s.Date <= to.Date)
            .OrderBy(s => s.Date)
            .Select(s => new PlayerSnapshotInfo(
                s.Date, s.CurrentAbility, s.Potential, s.Performance,
                s.TalentScore, s.Confidence, s.InjuryRisk))
            .ToListAsync(cancellationToken);
    }

    private static void Upsert(VisionDbContext db, Guid playerId, DateTime date, ScoreResult score)
    {
        var existing = db.PlayerSnapshots.Local.FirstOrDefault(s => s.PlayerId == playerId && s.Date == date)
                       ?? db.PlayerSnapshots.FirstOrDefault(s => s.PlayerId == playerId && s.Date == date);
        if (existing == null)
        {
            db.PlayerSnapshots.Add(new PlayerSnapshot
            {
                PlayerId = playerId,
                Date = date,
                CurrentAbility = score.CurrentAbility,
                Potential = score.Potential,
                Performance = score.Performance,
                TalentScore = score.TalentScore,
                Confidence = score.Confidence,
                InjuryRisk = score.InjuryRisk
            });
            return;
        }

        existing.CurrentAbility = score.CurrentAbility;
        existing.Potential = score.Potential;
        existing.Performance = score.Performance;
        existing.TalentScore = score.TalentScore;
        existing.Confidence = score.Confidence;
        existing.InjuryRisk = score.InjuryRisk;
    }

    private static async Task<Player> LoadPlayerAsync(VisionDbContext db, Guid playerId,
        CancellationToken cancellationToken) =>
        await db.Players.AsNoTracking()
            .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
            .Include(p => p.MatchStats)
            .Include(p => p.Injuries)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == playerId, cancellationToken)
        ?? throw new InvalidOperationException("Joueur introuvable.");

    private async Task<List<Player>> LoadVisiblePlayersAsync(VisionDbContext db,
        CancellationToken cancellationToken) =>
        await AccessGuard.FilterPlayers(
                db.Players.AsNoTracking()
                    .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
                    .Include(p => p.MatchStats)
                    .Include(p => p.Injuries)
                    .AsSplitQuery(), _user)
            .ToListAsync(cancellationToken);
}
