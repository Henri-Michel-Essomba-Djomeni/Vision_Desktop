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

// Strategies (visibilite Staff ou Squad apres publication) et seances
// d'entrainement (creation gardee par role et portee, notification immediate
// aux joueurs des postes cibles dans le service)
public sealed class TacticsService : ITacticsService
{
    private static readonly HashSet<UserRole> SessionCreatorRoles =
    [
        UserRole.Admin, UserRole.HeadCoach, UserRole.GoalkeeperCoach, UserRole.DefenderCoach,
        UserRole.MidfieldCoach, UserRole.AttackerCoach, UserRole.FitnessCoach
    ];

    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly INotificationService? _notifications;

    public TacticsService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        INotificationService? notifications = null)
    {
        _factory = factory;
        _user = user;
        _notifications = notifications;
    }

    private bool IsAdminOrHeadCoach => _user.Role is UserRole.Admin or UserRole.HeadCoach;

    // ===== Strategies =====

    public async Task<IReadOnlyList<StrategyInfo>> GetStrategiesAsync(
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var strategies = await db.Strategies.AsNoTracking()
            .Include(s => s.CreatedBy)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(cancellationToken);

        if (_user.Role == UserRole.Player)
        {
            if (!_user.PlayerId.HasValue) return [];
            var relevant = await SquadLineupIdsForPlayerAsync(db, _user.PlayerId.Value, cancellationToken);
            return strategies
                .Where(s => s.Visibility == StrategyVisibility.Squad && s.PublishedAt != null
                            && (s.LineupId == null || relevant.Contains(s.LineupId.Value)))
                .Select(Map)
                .ToList();
        }

        if (IsAdminOrHeadCoach) return strategies.Select(Map).ToList();
        if (_user.Can(Permission.ManageTactics))
            return strategies
                .Where(s => s.CreatedById == _user.UserId
                            || s.Visibility == StrategyVisibility.Staff
                            || s.PublishedAt != null)
                .Select(Map)
                .ToList();
        return strategies.Where(s => s.PublishedAt != null).Select(Map).ToList();
    }

    public async Task<StrategyInfo> CreateStrategyAsync(StrategyCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageTactics);
        var title = request.Title?.Trim() ?? "";
        if (title.Length == 0)
            throw new InvalidOperationException("Le titre de la stratégie est obligatoire.");
        if (string.IsNullOrWhiteSpace(request.Content))
            throw new InvalidOperationException("Le contenu de la stratégie est obligatoire.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        if (request.LineupId.HasValue)
        {
            var lineup = await db.Lineups.AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == request.LineupId.Value, cancellationToken);
            if (lineup == null)
                throw new InvalidOperationException("Composition introuvable.");
            var canUse = IsAdminOrHeadCoach
                         || lineup.CreatedById == _user.UserId
                         || lineup.Status == LineupStatus.Published;
            if (!canUse)
                throw new UnauthorizedAccessException("Accès refusé à cette composition.");
        }

        var strategy = new Strategy
        {
            Title = title,
            Content = request.Content.Trim(),
            MatchDate = request.MatchDate,
            LineupId = request.LineupId,
            Visibility = request.Visibility,
            CreatedById = _user.UserId,
            CreatedAt = DateTime.Now,
            PublishedAt = request.Publish ? DateTime.Now : null
        };
        db.Strategies.Add(strategy);
        await db.SaveChangesAsync(cancellationToken);
        strategy.CreatedBy = _user.CurrentUser;
        return Map(strategy);
    }

    public async Task<StrategyInfo> PublishStrategyAsync(Guid strategyId,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var strategy = await db.Strategies.Include(s => s.CreatedBy)
            .FirstOrDefaultAsync(s => s.Id == strategyId, cancellationToken)
            ?? throw new InvalidOperationException("Stratégie introuvable.");
        EnsureCanManageStrategy(strategy);
        strategy.PublishedAt ??= DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);
        return Map(strategy);
    }

    public async Task DeleteStrategyAsync(Guid strategyId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var strategy = await db.Strategies
            .FirstOrDefaultAsync(s => s.Id == strategyId, cancellationToken)
            ?? throw new InvalidOperationException("Stratégie introuvable.");
        EnsureCanManageStrategy(strategy);
        db.Strategies.Remove(strategy);
        await db.SaveChangesAsync(cancellationToken);
    }

    private void EnsureCanManageStrategy(Strategy strategy)
    {
        if (IsAdminOrHeadCoach || strategy.CreatedById == _user.UserId) return;
        throw new UnauthorizedAccessException(
            "Seul le créateur (ou l'administrateur et l'entraîneur principal) peut gérer cette stratégie.");
    }

    private static async Task<HashSet<Guid>> SquadLineupIdsForPlayerAsync(VisionDbContext db,
        Guid playerId, CancellationToken cancellationToken) =>
        (await db.LineupSlots.AsNoTracking()
            .Where(s => s.PlayerId == playerId)
            .Select(s => s.LineupId)
            .Distinct()
            .ToListAsync(cancellationToken))
        .ToHashSet();

    private static StrategyInfo Map(Strategy s) => new(
        s.Id, s.Title, s.Content, s.MatchDate, s.LineupId, s.Visibility,
        s.CreatedBy?.DisplayName ?? "", s.CreatedAt, s.PublishedAt);

    // ===== Seances d'entrainement =====

    public async Task<IReadOnlyList<TrainingSessionInfo>> GetSessionsAsync(DateTime from, DateTime to,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        from = from.Date;
        to = to.Date;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var sessions = await db.TrainingSessions.AsNoTracking()
            .Include(s => s.Coach)
            .Where(s => s.Date >= from && s.Date < to.AddDays(1))
            .OrderBy(s => s.Date)
            .ToListAsync(cancellationToken);

        if (_user.Role == UserRole.Player)
        {
            if (!_user.PlayerId.HasValue) return [];
            var position = await db.Players.AsNoTracking()
                .Where(p => p.Id == _user.PlayerId.Value)
                .Select(p => (Position?)p.PrimaryPosition)
                .FirstOrDefaultAsync(cancellationToken);
            if (position == null) return [];
            return sessions
                .Where(s => TrainingPositions.Parse(s.TargetPositions).Contains(position.Value))
                .Select(Map)
                .ToList();
        }

        var visible = IsPosteCoach(_user.Role)
            ? sessions.Where(s => s.CoachId == _user.UserId
                                  || TrainingPositions.Parse(s.TargetPositions)
                                      .Any(p => _user.AllowedPositions().Contains(p)))
            : sessions;
        return visible.Select(Map).ToList();
    }

    public async Task<TrainingSessionInfo> CreateSessionAsync(TrainingSessionCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (!SessionCreatorRoles.Contains(_user.Role))
            throw new UnauthorizedAccessException(
                "Seuls l'entraîneur principal, les coachs de poste et le préparateur physique créent des séances.");

        var title = request.Title?.Trim() ?? "";
        if (title.Length == 0)
            throw new InvalidOperationException("Le titre de la séance est obligatoire.");
        var targets = (request.TargetPositions ?? []).Distinct().ToList();
        if (targets.Count == 0)
            throw new InvalidOperationException("La séance doit cibler au moins un poste.");

        // Un coach de poste ne cree que pour ses postes
        if (IsPosteCoach(_user.Role)
            && targets.Any(p => !_user.AllowedPositions().Contains(p)))
            throw new UnauthorizedAccessException(
                "Un coach de poste ne peut cibler que les postes de son secteur.");

        var session = new TrainingSession
        {
            Date = request.Date.Date,
            Type = request.Type,
            Title = title,
            Details = request.Details?.Trim() ?? "",
            CoachId = _user.UserId,
            TargetPositions = TrainingPositions.Join(targets),
            CreatedAt = DateTime.Now
        };

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        db.TrainingSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        await NotifyTargetedPlayersAsync(db, session, targets, cancellationToken);
        session.Coach = _user.CurrentUser;
        return Map(session);
    }

    private async Task NotifyTargetedPlayersAsync(VisionDbContext db, TrainingSession session,
        IReadOnlyList<Position> targets, CancellationToken cancellationToken)
    {
        if (_notifications == null) return;
        var playerIds = await db.Players.AsNoTracking()
            .Where(p => targets.Contains(p.PrimaryPosition))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
        if (playerIds.Count == 0) return;

        var accounts = await db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Player && u.IsActive && u.PlayerId.HasValue
                        && playerIds.Contains(u.PlayerId.Value))
            .ToListAsync(cancellationToken);

        foreach (var account in accounts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var body = session.Details.Length > 160 ? session.Details[..160] + "..." : session.Details;
                await _notifications.CreateAsync(new NotificationCreateRequest(
                    account.Id,
                    NotificationType.TrainingSession,
                    $"Séance : {session.Title}",
                    $"Séance {TrainingPositions.TypeLabel(session.Type)} le {session.Date:dd/MM/yyyy} : {session.Title}."
                        + (body.Length > 0 ? $" {body}" : ""),
                    NotificationPriority.Normal,
                    NotificationTargetKind.TrainingSession,
                    session.Id,
                    $"training:{session.Id}:{account.PlayerId}",
                    _user.UserId), cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch { /* les autres joueurs restent notifies */ }
        }
    }

    private static bool IsPosteCoach(UserRole role) => role is
        UserRole.GoalkeeperCoach or UserRole.DefenderCoach
        or UserRole.MidfieldCoach or UserRole.AttackerCoach;

    private static TrainingSessionInfo Map(TrainingSession s) => new(
        s.Id, s.Date, s.Type, s.Title, s.Details,
        s.Coach?.DisplayName ?? "",
        TrainingPositions.Parse(s.TargetPositions));
}
