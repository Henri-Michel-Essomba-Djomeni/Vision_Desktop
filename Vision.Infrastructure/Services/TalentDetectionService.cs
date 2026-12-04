using System.Text.Json;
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

// Charge le vivier, calcule les scores, filtre, classe et historise les resultats
public class TalentDetectionService : ITalentDetectionService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly ICurrentUserContext _user;

    public TalentDetectionService(IDbContextFactory<VisionDbContext> factory, IScoringEngine engine,
        ISettingsService settings, ICurrentUserContext user)
    {
        _factory = factory;
        _engine = engine;
        _settings = settings;
        _user = user;
    }

    public async Task<IReadOnlyList<TalentRanking>> SearchAsync(TalentSearchCriteria criteria)
    {
        AccessGuard.EnsureAuthenticated(_user);
        var config = await _settings.GetConfigAsync();
        await using var db = await _factory.CreateDbContextAsync();
        var players = await AccessGuard.FilterPlayers(db.Players.AsNoTracking()
            .Where(p => p.Status != PlayerStatus.Archived)
            .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
            .Include(p => p.MatchStats)
            .Include(p => p.Injuries)
            .AsSplitQuery(), _user)
            .ToListAsync();

        var asOf = DateTime.Today;
        var scored = ScoringInputBuilder.ScoreAll(players, _engine, config, asOf);
        var rankings = scored
            .Where(s => TalentDetectionRules.Matches(criteria, s.Player.Age(asOf), s.Player.PrimaryPosition,
                s.Score, config))
            .Select(s => new TalentRanking { Player = s.Player, Score = s.Score })
            .ToList();
        var ranked = TalentDetectionRules.Rank(rankings);

        foreach (var item in ranked)
            db.TalentReports.Add(new TalentReport
            {
                PlayerId = item.Player.Id,
                GeneratedAt = DateTime.UtcNow,
                CurrentAbility = item.Score.CurrentAbility,
                Potential = item.Score.Potential,
                Performance = item.Score.Performance,
                TalentScore = item.Score.TalentScore,
                Confidence = item.Score.Confidence,
                InjuryRisk = item.Score.InjuryRisk,
                Profile = item.Score.Profile,
                Archetype = item.Score.Archetype,
                Recommendation = item.Score.Recommendation,
                JustificationJson = JsonSerializer.Serialize(item.Score.Justification)
            });
        if (ranked.Count > 0) await db.SaveChangesAsync();
        return ranked;
    }
}
