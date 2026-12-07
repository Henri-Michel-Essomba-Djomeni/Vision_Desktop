using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Benchmark;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Benchmark des joueurs comparables : population chargee en service, portee
// appliquee ici (un Player ne recoit que son benchmark anonyme ; la version
// nominative est reservee aux roles staff autorises, dans leur portee).
public sealed class BenchmarkService : IBenchmarkService
{
    private static readonly HashSet<UserRole> StaffRoles =
    [
        UserRole.Admin, UserRole.HeadCoach, UserRole.GoalkeeperCoach, UserRole.DefenderCoach,
        UserRole.MidfieldCoach, UserRole.AttackerCoach, UserRole.Analyst
    ];

    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly IPeerBenchmarkService _peer;

    public BenchmarkService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IScoringEngine engine, ISettingsService settings, IPeerBenchmarkService peer)
    {
        _factory = factory;
        _user = user;
        _engine = engine;
        _settings = settings;
        _peer = peer;
    }

    public async Task<BenchmarkResult> GetAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var target = await LoadTargetAsync(db, playerId, cancellationToken);
        EnsureScope(target);
        var inputs = await LoadInputsAsync(db, cancellationToken);
        var targetInput = inputs.First(i => i.Id == playerId);
        return _peer.Compute(targetInput, inputs);
    }

    public async Task<BenchmarkStaffView> GetStaffAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (!StaffRoles.Contains(_user.Role))
            throw new UnauthorizedAccessException(
                "La liste nominative de la cohorte est réservée au staff autorisé (entraîneur principal, coachs de poste, analyste, administrateur).");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var target = await LoadTargetAsync(db, playerId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, target);

        var inputs = await LoadInputsAsync(db, cancellationToken);
        var targetInput = inputs.First(i => i.Id == playerId);
        var cohortInputs = _peer.SelectCohort(targetInput, inputs);
        var members = cohortInputs
            .Select(i => new BenchmarkCohortMember(
                i.Id,
                i.FullNameForStaff,
                Labels.Position(i.Position),
                i.AgeYears))
            .ToList();
        return new BenchmarkStaffView(_peer.Compute(targetInput, inputs), members);
    }

    private void EnsureScope(Player target)
    {
        if (_user.Role == UserRole.Player)
        {
            if (_user.PlayerId != target.Id)
                throw new UnauthorizedAccessException("Un joueur ne peut consulter que son propre benchmark.");
            return;
        }
        AccessGuard.EnsureCanViewPlayer(_user, target);
    }

    private async Task<Player> LoadTargetAsync(VisionDbContext db, Guid playerId,
        CancellationToken cancellationToken) =>
        await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId, cancellationToken)
        ?? throw new InvalidOperationException("Joueur introuvable.");

    // Population complete (non archivee) avec scores recalcules comme en production
    private async Task<List<BenchmarkPlayerInput>> LoadInputsAsync(VisionDbContext db,
        CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var players = await db.Players.AsNoTracking()
            .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
            .Include(p => p.MatchStats)
            .Include(p => p.Injuries)
            .AsSplitQuery()
            .Where(p => p.Status != PlayerStatus.Archived)
            .ToListAsync(cancellationToken);

        var peers = ScoringInputBuilder.PeerAverages(players, today);
        var config = await _settings.GetConfigAsync();
        var snapshotsByPlayer = await db.PlayerSnapshots.AsNoTracking()
            .Where(s => s.Date <= today.AddDays(-60))
            .OrderByDescending(s => s.Date)
            .ToListAsync(cancellationToken);

        return players.Select(player =>
        {
            var input = ScoringInputBuilder.Build(player, today,
                peers.GetValueOrDefault(player.PrimaryPosition));
            var score = _engine.Compute(input, config);
            var minutes = player.MatchStats.Sum(m => m.MinutesPlayed);
            var attempted = player.MatchStats.Sum(m => m.PassesAttempted);
            var completed = player.MatchStats.Sum(m => m.PassesCompleted);

            double? progress = null;
            var past = snapshotsByPlayer.FirstOrDefault(s => s.PlayerId == player.Id);
            if (past != null) progress = score.CurrentAbility - past.CurrentAbility;

            return new BenchmarkPlayerInput(
                player.Id,
                player.PrimaryPosition,
                player.Age(today),
                player.HeightCm,
                player.Status == PlayerStatus.Archived,
                score.CurrentAbility,
                score.Potential,
                score.Performance,
                score.TalentScore,
                progress ?? 0,
                CurrentAbilityCalculator.AttributeProfile(input.Evaluations),
                minutes > 0 ? player.MatchStats.Sum(m => m.Goals) * 90.0 / minutes : 0,
                minutes > 0 ? player.MatchStats.Sum(m => m.Assists) * 90.0 / minutes : 0,
                attempted > 0 ? completed * 100.0 / attempted : null)
            {
                FullNameForStaff = player.FullName
            };
        }).ToList();
    }
}
