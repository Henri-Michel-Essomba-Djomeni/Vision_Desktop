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

// Cree les alertes automatiques visibles par le role connecte, sans doublon (DedupKey)
public class NotificationGenerator : INotificationGenerator
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly ISettingsService _settings;
    private readonly IScoringEngine _scoring;
    private readonly INotificationService _notifications;

    public NotificationGenerator(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        ISettingsService settings, IScoringEngine scoring, INotificationService notifications)
    {
        _factory = factory;
        _user = user;
        _settings = settings;
        _scoring = scoring;
        _notifications = notifications;
    }

    public async Task<int> GenerateAsync(CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        var today = DateTime.Today;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var created = 0;

        // Rappel des seances de demain aux joueurs des postes cibles
        // (genere aussi a la connexion d'un joueur, dedup par destinataire)
        var tomorrow = today.AddDays(1);
        var sessions = await db.TrainingSessions.AsNoTracking()
            .Where(s => s.Date >= tomorrow && s.Date < tomorrow.AddDays(1))
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            var targets = TrainingPositions.Parse(session.TargetPositions);
            if (targets.Count == 0) continue;
            var playerIds = await db.Players.AsNoTracking()
                .Where(p => targets.Contains(p.PrimaryPosition))
                .Select(p => p.Id)
                .ToListAsync(cancellationToken);
            var accounts = await db.Users.AsNoTracking()
                .Where(u => u.Role == UserRole.Player && u.IsActive && u.PlayerId.HasValue
                            && playerIds.Contains(u.PlayerId.Value))
                .ToListAsync(cancellationToken);
            foreach (var account in accounts)
            {
                var result = await _notifications.CreateAsync(new NotificationCreateRequest(
                    account.Id, NotificationType.TrainingSession, "Séance demain",
                    $"Rappel : séance « {session.Title} » demain {session.Date:dd/MM/yyyy} ({TrainingPositions.TypeLabel(session.Type)}).",
                    NotificationPriority.Normal, NotificationTargetKind.TrainingSession, session.Id,
                    $"training-reminder:{session.Id}:{account.PlayerId}"), cancellationToken);
                if (result != null) created++;
            }
        }

        if (_user.Role == UserRole.Player) return created; // le joueur ne recoit que des messages

        // Donnees chargees puis filtrees par la portee du role
        var players = await db.Players.AsNoTracking()
            .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
            .Include(p => p.Evaluations).ThenInclude(e => e.Evaluator)
            .Include(p => p.MatchStats)
            .Include(p => p.Injuries)
            .Include(p => p.Contracts)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        var visible = AccessGuard.FilterPlayers(players, _user, p => p).ToList();

        // Contrat expirant sous 6 mois (jamais pour un medecin : pas de permission finance)
        if (_user.Can(Permission.ViewContractsFinance))
        {
            foreach (var contract in visible.SelectMany(p => p.Contracts.Select(c => (Player: p, Contract: c)))
                         .Where(x => x.Contract.EndDate >= today && x.Contract.EndDate <= today.AddMonths(6)))
            {
                var result = await _notifications.CreateAsync(new NotificationCreateRequest(
                    _user.UserId, NotificationType.ContractExpiring, "Contrat expirant",
                    $"{contract.Player.FullName} : contrat jusqu'au {contract.Contract.EndDate:dd/MM/yyyy}.",
                    NotificationPriority.High, NotificationTargetKind.Contract, contract.Player.Id,
                    $"contract:{contract.Contract.Id}"), cancellationToken);
                if (result != null) created++;
            }
        }

        // Retour de blessure prevu sous 7 jours
        if (_user.Can(Permission.ViewMedical))
        {
            foreach (var injury in visible.SelectMany(p => p.Injuries.Select(i => (Player: p, Injury: i)))
                         .Where(x => x.Injury.ActualReturn == null &&
                                     x.Injury.ExpectedReturn >= today &&
                                     x.Injury.ExpectedReturn <= today.AddDays(7)))
            {
                var result = await _notifications.CreateAsync(new NotificationCreateRequest(
                    _user.UserId, NotificationType.InjuryReturn, "Retour de blessure",
                    $"{injury.Player.FullName} : retour prévu le {injury.Injury.ExpectedReturn:dd/MM/yyyy} " +
                    $"({injury.Injury.BodyPart}).",
                    NotificationPriority.High, NotificationTargetKind.Injury, injury.Player.Id,
                    $"injury-return:{injury.Injury.Id}"), cancellationToken);
                if (result != null) created++;
            }
        }

        // Confiance faible sur des joueurs ayant deja des donnees
        if (_user.Can(Permission.CreateEvaluation))
        {
            var config = await _settings.GetConfigAsync();
            var scored = ScoringInputBuilder.ScoreAll(visible, _scoring, config, today);
            foreach (var (player, score) in scored)
            {
                if (player.Evaluations.Count == 0 && player.MatchStats.Count == 0) continue;
                if (score.Confidence >= config.MinConfidence) continue;

                var result = await _notifications.CreateAsync(new NotificationCreateRequest(
                    _user.UserId, NotificationType.LowConfidence, "Confiance faible",
                    $"{player.FullName} : données insuffisantes pour conclure ({score.Confidence:P0}).",
                    NotificationPriority.Low, NotificationTargetKind.Player, player.Id,
                    $"low-confidence:{player.Id}"), cancellationToken);
                if (result != null) created++;
            }
        }

        // Nouvelles evaluations des 7 derniers jours (hors auto-evaluation)
        if (_user.Can(Permission.ViewAllPlayers))
        {
            foreach (var evaluation in visible.SelectMany(p => p.Evaluations.Select(e => (Player: p, Evaluation: e)))
                         .Where(x => x.Evaluation.Date >= today.AddDays(-7) && x.Evaluation.Date <= today &&
                                     x.Evaluation.EvaluatorId != _user.UserId))
            {
                var evaluator = evaluation.Evaluation.Evaluator?.DisplayName;
                var suffix = string.IsNullOrWhiteSpace(evaluator) ? "" : $" par {evaluator}";
                var result = await _notifications.CreateAsync(new NotificationCreateRequest(
                    _user.UserId, NotificationType.NewEvaluation, "Nouvelle évaluation",
                    $"{evaluation.Player.FullName} a été évalué le {evaluation.Evaluation.Date:dd/MM/yyyy}{suffix}.",
                    NotificationPriority.Normal, NotificationTargetKind.Evaluation, evaluation.Player.Id,
                    $"evaluation:{evaluation.Evaluation.Id}"), cancellationToken);
                if (result != null) created++;
            }
        }

        return created;
    }
}
