using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Ajout d'une evaluation et enregistrement d'un instantane du score
public class EvaluationService : IEvaluationService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly ICurrentUserContext _user;
    private readonly ISnapshotService? _snapshots;

    public EvaluationService(IDbContextFactory<VisionDbContext> factory, IScoringEngine engine, ISettingsService settings,
        ICurrentUserContext user, ISnapshotService? snapshots = null)
    {
        _factory = factory;
        _engine = engine;
        _settings = settings;
        _user = user;
        _snapshots = snapshots;
    }

    public async Task<Evaluation> AddAsync(Evaluation evaluation)
    {
        AccessGuard.EnsurePermission(_user, Permission.CreateEvaluation);
        await EnsurePlayerAccessAsync(evaluation.PlayerId);
        await using var db = await _factory.CreateDbContextAsync();
        db.Evaluations.Add(evaluation);
        await db.SaveChangesAsync();
        await SaveReportAsync(db, evaluation.PlayerId);
        await CaptureSnapshotQuietlyAsync(evaluation.PlayerId);
        return evaluation;
    }

    // Instantane du jour apres la saisie, sans jamais faire echouer l'enregistrement
    private async Task CaptureSnapshotQuietlyAsync(Guid playerId)
    {
        if (_snapshots == null) return;
        try { await _snapshots.CaptureAsync(playerId); }
        catch (OperationCanceledException) { throw; }
        catch { /* l'evaluation est deja enregistree */ }
    }

    public async Task<IReadOnlyList<Evaluation>> GetHistoryAsync(Guid playerId)
    {
        await EnsurePlayerAccessAsync(playerId);
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Evaluations.AsNoTracking()
            .Include(e => e.Scores)
            .Include(e => e.Evaluator)
            .Where(e => e.PlayerId == playerId)
            .OrderByDescending(e => e.Date)
            .ToListAsync();
    }

    // Recalcule le score complet apres la saisie et garde la justification en JSON
    private async Task SaveReportAsync(VisionDbContext db, Guid playerId)
    {
        var players = await AccessGuard.FilterPlayers(ForScoring(db), _user).ToListAsync();
        var player = players.FirstOrDefault(p => p.Id == playerId);
        if (player == null) return;

        var asOf = DateTime.Today;
        var peers = ScoringInputBuilder.PeerAverages(players, asOf);
        var config = await _settings.GetConfigAsync();
        var score = _engine.Compute(
            ScoringInputBuilder.Build(player, asOf, peers.GetValueOrDefault(player.PrimaryPosition)), config);

        db.TalentReports.Add(new TalentReport
        {
            PlayerId = playerId,
            GeneratedAt = DateTime.UtcNow,
            CurrentAbility = score.CurrentAbility,
            Potential = score.Potential,
            Performance = score.Performance,
            TalentScore = score.TalentScore,
            Confidence = score.Confidence,
            InjuryRisk = score.InjuryRisk,
            Profile = score.Profile,
            Archetype = score.Archetype,
            Recommendation = score.Recommendation,
            JustificationJson = JsonSerializer.Serialize(score.Justification)
        });
        await db.SaveChangesAsync();
    }

    private async Task EnsurePlayerAccessAsync(Guid playerId)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId)
                     ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);
    }

    private static IQueryable<Player> ForScoring(VisionDbContext db) => db.Players.AsNoTracking()
        .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
        .Include(p => p.MatchStats)
        .Include(p => p.Injuries)
        .AsSplitQuery();
}
