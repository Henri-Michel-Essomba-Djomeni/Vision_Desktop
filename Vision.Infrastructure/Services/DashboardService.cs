using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

public class DashboardService : IDashboardService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly ICurrentUserContext _user;

    public DashboardService(IDbContextFactory<VisionDbContext> factory, IScoringEngine engine, ISettingsService settings,
        ICurrentUserContext user)
    {
        _factory = factory;
        _engine = engine;
        _settings = settings;
        _user = user;
    }

    public async Task<DashboardSummary> GetSummaryAsync()
    {
        AccessGuard.EnsureAuthenticated(_user);
        var config = await _settings.GetConfigAsync();
        await using var db = await _factory.CreateDbContextAsync();

        var players = await AccessGuard.FilterPlayers(db.Players.AsNoTracking()
            .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
            .Include(p => p.MatchStats)
            .Include(p => p.Injuries)
            .Include(p => p.Contracts)
            .Include(p => p.Goals)
            .Where(p => p.Status != PlayerStatus.Archived)
            .AsSplitQuery(), _user)
            .ToListAsync();

        var today = DateTime.Today;
        var scored = ScoringInputBuilder.ScoreAll(players, _engine, config, today);
        var summary = new DashboardSummary
        {
            PlayersTracked = players.Count,
            TalentsDetected = scored.Count(s => s.Score.Profile is PlayerProfile.Gem or PlayerProfile.ConfirmedElite),
            HighRiskPlayers = scored.Count(s => s.Score.RiskLevel == RiskLevel.High),
            ActiveInjuries = players.Sum(p => p.Injuries.Count(i => i.ActualReturn == null)),
            OpenGoals = players.Sum(p => p.Goals.Count(g => g.Status == GoalStatus.InProgress)),
            AverageTalentScore = scored.Count > 0 ? scored.Average(s => s.Score.TalentScore) : 0
        };

        // Contrats expirant sous 6 mois
        var canViewContracts = AccessGuard.CanViewContracts(_user);
        var expiring = canViewContracts
            ? players.SelectMany(p => p.Contracts.Select(c => (Player: p, Contract: c)))
                .Where(x => x.Contract.EndDate >= today && x.Contract.EndDate <= today.AddDays(180))
                .OrderBy(x => x.Contract.EndDate).ToList()
            : new List<(Domain.Entities.Player Player, Domain.Entities.Contract Contract)>();
        summary.ExpiringContracts = expiring.Count;

        // Top 5
        summary.TopTalents = scored.OrderByDescending(s => s.Score.TalentScore).Take(5)
            .Select(s => new TopTalentItem(s.Player.Id, s.Player.FullName, s.Player.PrimaryPosition,
                s.Player.Age(today), s.Score.Profile, s.Score.TalentScore)).ToList();

        // Evolution du score moyen sur 12 mois (calcule a la fin de chaque mois)
        for (int k = 11; k >= 0; k--)
        {
            var asOf = today.AddMonths(-k);
            var withData = players.Where(p => p.Evaluations.Any(e => e.Date <= asOf)).ToList();
            if (withData.Count == 0) continue;
            var monthly = ScoringInputBuilder.ScoreAll(withData, _engine, config, asOf);
            summary.ScoreTrend.Add(new TrendPointData(asOf, monthly.Average(s => s.Score.TalentScore)));
        }

        // Alertes
        var fr = Labels.Culture;
        foreach (var x in expiring.Take(5))
        {
            int days = (int)(x.Contract.EndDate - today).TotalDays;
            summary.Alerts.Add(new DashboardAlert(AlertKind.Contract, x.Player.Id,
                $"Le contrat de {x.Player.FullName} expire dans {days} jours ({x.Contract.EndDate.ToString("dd/MM/yyyy", fr)}).", days <= 60));
        }
        foreach (var p in players)
            foreach (var inj in p.Injuries.Where(i => i.ActualReturn == null).OrderBy(i => i.ExpectedReturn))
                summary.Alerts.Add(new DashboardAlert(AlertKind.Injury, p.Id,
                    $"{p.FullName} : retour de blessure prévu le {inj.ExpectedReturn.ToString("dd/MM/yyyy", fr)} ({inj.BodyPart.ToLower()}).", false));
        foreach (var s in scored.Where(s => s.Score.Confidence < config.MinConfidence).OrderBy(s => s.Score.Confidence).Take(5))
            summary.Alerts.Add(new DashboardAlert(AlertKind.Data, s.Player.Id,
                $"Confiance faible pour {s.Player.FullName} ({Math.Round(s.Score.Confidence * 100)} %) : données insuffisantes.", false));

        return summary;
    }
}
