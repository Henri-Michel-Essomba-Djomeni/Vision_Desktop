using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

// Ajout d'une evaluation et enregistrement d'un instantane du score
public class EvaluationService : IEvaluationService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;

    public EvaluationService(IDbContextFactory<VisionDbContext> factory, IScoringEngine engine, ISettingsService settings)
    {
        _factory = factory;
        _engine = engine;
        _settings = settings;
    }

    public async Task<Evaluation> AddAsync(Evaluation evaluation)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.Evaluations.Add(evaluation);
        await db.SaveChangesAsync();
        await SaveReportAsync(db, evaluation.PlayerId);
        return evaluation;
    }

    public async Task<IReadOnlyList<Evaluation>> GetHistoryAsync(Guid playerId)
    {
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
        var players = await ForScoring(db).ToListAsync();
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

    private static IQueryable<Player> ForScoring(VisionDbContext db) => db.Players.AsNoTracking()
        .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
        .Include(p => p.MatchStats)
        .Include(p => p.Injuries)
        .AsSplitQuery();
}
