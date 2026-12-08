using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Tactics;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Compositions d'equipe : Admin et HeadCoach gerent tout ; coachs de poste et
// Analyst proposent (statut Proposal) dans leur portee ; le joueur ne voit que
// les compositions publiees le contenant ; Doctor/Fitness lisent les publiees.
public sealed class LineupService : ILineupService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly INotificationService? _notifications;
    private readonly IAuditLogService? _audit;

    public LineupService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IScoringEngine engine, ISettingsService settings,
        INotificationService? notifications = null, IAuditLogService? audit = null)
    {
        _factory = factory;
        _user = user;
        _engine = engine;
        _settings = settings;
        _notifications = notifications;
        _audit = audit;
    }

    private bool IsAdminOrHeadCoach => _user.Role is UserRole.Admin or UserRole.HeadCoach;

    public async Task<IReadOnlyList<LineupInfo>> GetVisibleAsync(
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineups = await LoadLineupsAsync(db, cancellationToken);
        return lineups
            .Where(l => CanView(l))
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => Map(l, null))
            .ToList();
    }

    public async Task<LineupInfo> GetAsync(Guid lineupId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await LoadLineupAsync(db, lineupId, cancellationToken);
        EnsureVisible(lineup);
        var inputs = await LoadScopedInputsAsync(db, cancellationToken);
        return Map(lineup, inputs);
    }

    public async Task<LineupSuggestion> SuggestPlayersAsync(FormationCode formation,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageTactics);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var inputs = await LoadScopedInputsAsync(db, cancellationToken);
        return LineupSuggester.Suggest(FormationLibrary.Get(formation), inputs.Values.Select(v => v.Suggest).ToList());
    }

    public async Task<LineupInfo> CreateAsync(LineupCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageTactics);
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0)
            throw new InvalidOperationException("Le nom de la composition est obligatoire.");

        var formation = FormationLibrary.Get(request.Formation);
        var lineup = new Lineup
        {
            Name = name,
            FormationCode = request.Formation,
            Opponent = string.IsNullOrWhiteSpace(request.Opponent) ? null : request.Opponent.Trim(),
            MatchDate = request.MatchDate,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Status = IsAdminOrHeadCoach ? LineupStatus.Draft : LineupStatus.Proposal,
            CreatedById = _user.UserId,
            CreatedAt = DateTime.Now
        };
        foreach (var slot in formation.Starters)
            lineup.Slots.Add(new LineupSlot
            {
                SlotIndex = slot.Index,
                SlotPosition = slot.Position,
                X = slot.X,
                Y = slot.Y,
                IsStarter = true
            });
        for (var i = 0; i < formation.BenchPositions.Count; i++)
        {
            lineup.Slots.Add(new LineupSlot
            {
                SlotIndex = 11 + i,
                SlotPosition = formation.BenchPositions[i],
                X = formation.BenchPositions.Count == 1 ? 0.5 : 0.1 + 0.8 * i / (formation.BenchPositions.Count - 1),
                Y = 0.95,
                IsStarter = false
            });
        }

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        db.Lineups.Add(lineup);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(lineup.Id, cancellationToken);
    }

    public async Task<LineupInfo> UpdateSlotsAsync(Guid lineupId,
        IReadOnlyList<LineupSlotUpdate> slots, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await LoadLineupAsync(db, lineupId, cancellationToken);
        EnsureCanEdit(lineup);

        foreach (var update in slots)
        {
            var slot = lineup.Slots.FirstOrDefault(s => s.SlotIndex == update.SlotIndex)
                       ?? throw new InvalidOperationException($"Poste {update.SlotIndex} introuvable.");
            if (update.PlayerId.HasValue)
            {
                var player = await db.Players.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == update.PlayerId.Value, cancellationToken)
                    ?? throw new InvalidOperationException("Joueur introuvable.");
                if (!IsAdminOrHeadCoach)
                    AccessGuard.EnsureCanViewPlayer(_user, player);
            }
            slot.PlayerId = update.PlayerId;
            slot.IsCaptain = update.IsCaptain;
            slot.Instruction = string.IsNullOrWhiteSpace(update.Instruction) ? null : update.Instruction.Trim();
        }

        var duplicates = lineup.Slots.Where(s => s.PlayerId.HasValue)
            .GroupBy(s => s.PlayerId!.Value).Any(g => g.Count() > 1);
        if (duplicates)
            throw new InvalidOperationException("Un même joueur ne peut pas occuper deux postes.");
        if (lineup.Slots.Count(s => s.IsStarter && s.IsCaptain) > 1)
            throw new InvalidOperationException("Un seul capitaine peut être désigné.");

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(lineupId, cancellationToken);
    }

    public async Task<LineupSuggestion> SuggestAsync(Guid lineupId,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await LoadLineupAsync(db, lineupId, cancellationToken);
        EnsureCanEdit(lineup);

        var inputs = await LoadScopedInputsAsync(db, cancellationToken);
        var suggestion = LineupSuggester.Suggest(
            FormationLibrary.Get(lineup.FormationCode), inputs.Values.Select(v => v.Suggest).ToList());

        foreach (var slot in lineup.Slots.Where(s => s.IsStarter))
        {
            var suggested = suggestion.Starters.FirstOrDefault(s => s.SlotIndex == slot.SlotIndex);
            slot.PlayerId = suggested?.PlayerId;
            slot.IsCaptain = suggested != null && suggested.PlayerId == suggestion.CaptainPlayerId;
        }
        var benchSlots = lineup.Slots.Where(s => !s.IsStarter).OrderBy(s => s.SlotIndex).ToList();
        for (var i = 0; i < benchSlots.Count; i++)
        {
            benchSlots[i].PlayerId = i < suggestion.Bench.Count ? suggestion.Bench[i].PlayerId : null;
            benchSlots[i].IsCaptain = false;
        }

        await db.SaveChangesAsync(cancellationToken);
        return suggestion;
    }

    public async Task<LineupInfo> PublishAsync(Guid lineupId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (!IsAdminOrHeadCoach)
            throw new UnauthorizedAccessException(
                "Seul l'administrateur ou l'entraîneur principal peut publier une composition.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await LoadLineupAsync(db, lineupId, cancellationToken);
        if (lineup.Status == LineupStatus.Published)
            throw new InvalidOperationException("Cette composition est déjà publiée.");

        var inputs = await LoadScopedInputsAsync(db, cancellationToken);
        var assignments = lineup.Slots.Where(s => s.IsStarter)
            .Select(s => new SlotAssignment(s.SlotIndex, s.SlotPosition, s.PlayerId, s.IsCaptain))
            .ToList();
        var availability = inputs.ToDictionary(kv => kv.Key, kv => kv.Value.Suggest.Availability);
        var validation = LineupValidator.Validate(assignments, availability);
        if (!validation.IsValid)
            throw new InvalidOperationException(
                "Composition invalide : " + string.Join(" ", validation.Errors));

        lineup.Status = LineupStatus.Published;
        lineup.PublishedAt = DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);

        await NotifyPlayersAsync(db, lineup, cancellationToken);
        if (_audit != null)
            await _audit.LogAsync(_user.UserId, "PublishLineup", "Lineup", lineup.Id.ToString());
        return await GetAsync(lineupId, cancellationToken);
    }

    public async Task<IReadOnlyList<LineupPlayerInfo>> GetAvailablePlayersAsync(
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageTactics);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var players = await LoadScopedPlayersAsync(db, cancellationToken);
        var config = await _settings.GetConfigAsync();
        return players
            .OrderBy(p => p.Player.PrimaryPosition)
            .ThenByDescending(p => p.Input.Suggest.TalentScore)
            .ThenBy(p => p.Player.FullName)
            .Select(p => new LineupPlayerInfo(
                p.Player.Id,
                p.Player.FullName,
                p.Player.PrimaryPosition,
                p.Player.SecondaryPosition,
                p.Input.Suggest.TalentScore,
                p.Input.Suggest.Availability,
                AvailabilityCalculator.Calculate(p.Input.AvailabilityInput, config.InjuryHighThreshold).Reason))
            .ToList();
    }

    public async Task<LineupInfo> UpdateMetaAsync(Guid lineupId, LineupCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0)
            throw new InvalidOperationException("Le nom de la composition est obligatoire.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await LoadLineupAsync(db, lineupId, cancellationToken);
        EnsureCanEdit(lineup);
        lineup.Name = name;
        lineup.Opponent = string.IsNullOrWhiteSpace(request.Opponent) ? null : request.Opponent.Trim();
        lineup.MatchDate = request.MatchDate;
        lineup.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(lineupId, cancellationToken);
    }

    public async Task<LineupPublishPreview> GetPublishPreviewAsync(Guid lineupId,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (!IsAdminOrHeadCoach)
            throw new UnauthorizedAccessException(
                "Seul l'administrateur ou l'entraîneur principal peut publier une composition.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await LoadLineupAsync(db, lineupId, cancellationToken);
        var assigned = lineup.Slots.Where(s => s.PlayerId.HasValue)
            .Select(s => s.PlayerId!.Value)
            .Distinct()
            .ToList();
        var withAccount = assigned.Count == 0
            ? 0
            : await db.Users.AsNoTracking()
                .CountAsync(u => u.Role == UserRole.Player && u.IsActive && u.PlayerId.HasValue
                                 && assigned.Contains(u.PlayerId.Value), cancellationToken);
        return new LineupPublishPreview(
            lineup.Name, assigned.Count, withAccount, assigned.Count - withAccount);
    }

    public async Task DeleteAsync(Guid lineupId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await LoadLineupAsync(db, lineupId, cancellationToken);
        EnsureCanEdit(lineup);
        if (lineup.Status == LineupStatus.Published && !IsAdminOrHeadCoach)
            throw new UnauthorizedAccessException(
                "Une composition publiée ne peut être supprimée que par l'administrateur ou l'entraîneur principal.");
        db.Lineups.Remove(lineup); // les postes suivent en cascade
        await db.SaveChangesAsync(cancellationToken);
    }

    // ===== Visibilite et edition =====

    private bool CanView(Lineup lineup)
    {
        if (_user.Role == UserRole.Player)
            return lineup.Status == LineupStatus.Published
                   && _user.PlayerId.HasValue
                   && lineup.Slots.Any(s => s.PlayerId == _user.PlayerId.Value);
        if (IsAdminOrHeadCoach) return true;
        if (_user.Can(Permission.ManageTactics))
            return lineup.CreatedById == _user.UserId || lineup.Status == LineupStatus.Published;
        return lineup.Status == LineupStatus.Published;
    }

    private void EnsureVisible(Lineup lineup)
    {
        if (!CanView(lineup))
            throw new UnauthorizedAccessException("Accès refusé à cette composition.");
    }

    private void EnsureCanEdit(Lineup lineup)
    {
        if (IsAdminOrHeadCoach) return;
        if (_user.Can(Permission.ManageTactics) && lineup.CreatedById == _user.UserId) return;
        throw new UnauthorizedAccessException(
            "Seules les compositions que vous avez créées peuvent être modifiées (ou l'administrateur et l'entraîneur principal).");
    }

    // ===== Publication : notification a chaque joueur concerne =====

    private async Task NotifyPlayersAsync(VisionDbContext db, Lineup lineup,
        CancellationToken cancellationToken)
    {
        if (_notifications == null) return;
        var announced = lineup.Slots.Where(s => s.PlayerId.HasValue).ToList();
        foreach (var slot in announced)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var account = await db.Users.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.PlayerId == slot.PlayerId
                                              && u.Role == UserRole.Player && u.IsActive, cancellationToken);
                if (account == null) continue;

                var title = lineup.Opponent != null
                    ? $"Composition contre {lineup.Opponent}"
                    : "Composition publiée";
                var body = $"Vous êtes aligné comme {Labels.Position(slot.SlotPosition)}"
                           + (slot.IsStarter ? " (titulaire)." : " (remplaçant).")
                           + (slot.IsCaptain ? " Vous êtes le capitaine." : "")
                           + $" Consigne : {slot.Instruction ?? "aucune consigne particulière"}.";
                if (lineup.Opponent != null) body += $" Adversaire : {lineup.Opponent}.";
                if (lineup.MatchDate.HasValue) body += $" Match le {lineup.MatchDate.Value:dd/MM/yyyy}.";

                await _notifications.CreateAsync(new NotificationCreateRequest(
                    account.Id,
                    NotificationType.LineupPublished,
                    title,
                    body,
                    NotificationPriority.Normal,
                    NotificationTargetKind.Lineup,
                    lineup.Id,
                    $"lineup-published:{lineup.Id}:{slot.PlayerId}",
                    _user.UserId), cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch { /* les autres joueurs restent notifies */ }
        }
    }

    // ===== Chargements =====

    private static async Task<Lineup> LoadLineupAsync(VisionDbContext db, Guid lineupId,
        CancellationToken cancellationToken) =>
        await db.Lineups
            .Include(l => l.CreatedBy)
            .Include(l => l.Slots).ThenInclude(s => s.Player)
            .FirstOrDefaultAsync(l => l.Id == lineupId, cancellationToken)
        ?? throw new InvalidOperationException("Composition introuvable.");

    private static async Task<List<Lineup>> LoadLineupsAsync(VisionDbContext db,
        CancellationToken cancellationToken) =>
        await db.Lineups.AsNoTracking()
            .Include(l => l.CreatedBy)
            .Include(l => l.Slots).ThenInclude(s => s.Player)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(cancellationToken);

    private sealed record ScopedInput(SuggestPlayerInput Suggest, PlayerAvailabilityInput AvailabilityInput);

    // Joueurs visibles dans la portee du role, scores et disponibilites recalcules
    private async Task<Dictionary<Guid, ScopedInput>> LoadScopedInputsAsync(VisionDbContext db,
        CancellationToken cancellationToken)
    {
        var players = await LoadScopedPlayersAsync(db, cancellationToken);
        return players.ToDictionary(p => p.Player.Id, p => p.Input);
    }

    private async Task<List<(Player Player, ScopedInput Input)>> LoadScopedPlayersAsync(
        VisionDbContext db, CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var players = await AccessGuard.FilterPlayers(
                db.Players.AsNoTracking()
                    .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
                    .Include(p => p.MatchStats)
                    .Include(p => p.Injuries)
                    .AsSplitQuery(), _user)
            .ToListAsync(cancellationToken);

        var peers = ScoringInputBuilder.PeerAverages(players, today);
        var config = await _settings.GetConfigAsync();
        var result = new List<(Player, ScopedInput)>();
        foreach (var player in players)
        {
            var input = ScoringInputBuilder.Build(player, today,
                peers.GetValueOrDefault(player.PrimaryPosition));
            var score = _engine.Compute(input, config);
            var minutes7 = player.MatchStats
                .Where(m => m.Date.Date >= today.AddDays(-6) && m.Date.Date <= today)
                .Sum(m => m.MinutesPlayed);
            var availabilityInput = new PlayerAvailabilityInput(
                player.Injuries.Any(i => i.ActualReturn == null),
                score.InjuryRisk,
                minutes7);
            var availability = AvailabilityCalculator.Calculate(availabilityInput, config.InjuryHighThreshold);
            result.Add((player, new ScopedInput(
                new SuggestPlayerInput(
                    player.Id,
                    player.PrimaryPosition,
                    player.SecondaryPosition,
                    score.TalentScore,
                    availability.Status,
                    CurrentAbilityCalculator.AttributeProfile(input.Evaluations)),
                availabilityInput)));
        }
        return result;
    }

    private static LineupInfo Map(Lineup lineup, Dictionary<Guid, ScopedInput>? inputs) => new(
        lineup.Id,
        lineup.Name,
        lineup.FormationCode,
        lineup.Opponent,
        lineup.MatchDate,
        lineup.Notes,
        lineup.Status,
        lineup.CreatedBy?.DisplayName ?? "",
        lineup.CreatedAt,
        lineup.PublishedAt,
        lineup.Slots.OrderBy(s => s.SlotIndex)
            .Select(s => new LineupSlotInfo(
                s.SlotIndex,
                s.SlotPosition,
                s.PlayerId,
                s.Player?.FullName,
                s.X,
                s.Y,
                s.IsStarter,
                s.IsCaptain,
                s.Instruction,
                s.PlayerId.HasValue && inputs != null && inputs.TryGetValue(s.PlayerId.Value, out var scoped)
                    ? scoped.Suggest.Availability
                    : null))
            .ToList());
}
