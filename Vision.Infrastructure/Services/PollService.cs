using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Sondages du staff : creation/vote gardes par permission et portee par poste,
// resultats agreges uniquement (les votants ne sont jamais exposes, meme en
// vue staff). Le joueur ne voit que ses sondages visibles et clos.
public sealed class PollService : IPollService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly INotificationService? _notifications;

    public PollService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        INotificationService? notifications = null)
    {
        _factory = factory;
        _user = user;
        _notifications = notifications;
    }

    public async Task<IReadOnlyList<PollInfo>> GetForPlayerAsync(Guid playerId,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);

        // Un joueur n'accede jamais aux sondages non publies, meme les siens
        if (_user.Role == UserRole.Player)
            return await GetVisibleForCurrentPlayerAsync(cancellationToken);

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await LoadPlayerAsync(db, playerId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, player);
        var polls = await LoadPollsAsync(db, p => p.PlayerId == playerId, cancellationToken);
        return await BuildInfosAsync(db, polls, cancellationToken);
    }

    public async Task<IReadOnlyList<PollInfo>> GetVisibleForCurrentPlayerAsync(
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (_user.Role != UserRole.Player || !_user.PlayerId.HasValue)
            throw new UnauthorizedAccessException("Réservé au portail joueur.");

        var playerId = _user.PlayerId.Value;
        var now = DateTime.Now;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var polls = await LoadPollsAsync(db,
            p => p.PlayerId == playerId && p.VisibleToPlayer &&
                 (p.ClosedAt != null || (p.ClosesAt != null && p.ClosesAt <= now)),
            cancellationToken);
        return await BuildInfosAsync(db, polls, cancellationToken);
    }

    public async Task<PollInfo> CreateAsync(PollCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.CreatePolls);

        var question = request.Question?.Trim() ?? "";
        if (question.Length == 0)
            throw new InvalidOperationException("La question du sondage est obligatoire.");
        if (question.Length > 500)
            throw new InvalidOperationException("La question ne peut pas dépasser 500 caractères.");

        var labels = (request.Options ?? [])
            .Select(o => o?.Trim() ?? "")
            .Where(o => o.Length > 0)
            .ToList();
        if (labels.Count < 2 || labels.Count > 6)
            throw new InvalidOperationException("Un sondage doit comporter entre 2 et 6 choix.");
        if (labels.Distinct(StringComparer.OrdinalIgnoreCase).Count() != labels.Count)
            throw new InvalidOperationException("Les choix du sondage doivent être différents.");

        if (request.ClosesAt.HasValue && request.ClosesAt.Value <= DateTime.Now)
            throw new InvalidOperationException("La date de clôture doit être dans le futur.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await LoadPlayerAsync(db, request.PlayerId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, player);

        var poll = new Poll
        {
            PlayerId = player.Id,
            Question = question,
            CreatedById = _user.UserId,
            CreatedAt = DateTime.Now,
            ClosesAt = request.ClosesAt,
            VisibleToPlayer = request.VisibleToPlayer,
            IsAnonymous = request.IsAnonymous
        };
        for (var i = 0; i < labels.Count; i++)
            poll.Options.Add(new PollOption { Label = labels[i], SortOrder = i });

        db.Polls.Add(poll);
        await db.SaveChangesAsync(cancellationToken);

        if (poll.VisibleToPlayer)
            await NotifyPlayerQuietlyAsync(db, poll, cancellationToken);

        return (await BuildInfosAsync(db, [poll], cancellationToken))[0];
    }

    public async Task VoteAsync(Guid pollId, Guid optionId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.Vote);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var poll = await LoadPollAsync(db, pollId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, poll.Player!);

        if (!poll.IsOpen(DateTime.Now))
            throw new InvalidOperationException("Ce sondage est clôs : le vote est impossible.");
        if (poll.Options.All(o => o.Id != optionId))
            throw new InvalidOperationException("Ce choix ne fait pas partie du sondage.");

        var already = await db.PollVotes.AsNoTracking()
            .AnyAsync(v => v.PollId == pollId && v.VoterId == _user.UserId, cancellationToken);
        if (already)
            throw new InvalidOperationException("Vous avez déjà voté pour ce sondage.");

        db.PollVotes.Add(new PollVote
        {
            PollId = pollId,
            OptionId = optionId,
            VoterId = _user.UserId,
            At = DateTime.Now
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            var raced = await db.PollVotes.AsNoTracking()
                .AnyAsync(v => v.PollId == pollId && v.VoterId == _user.UserId, cancellationToken);
            if (!raced) throw;
            // Course entre deux votes simultanes : l'index unique tranche
            throw new InvalidOperationException("Vous avez déjà voté pour ce sondage.");
        }
    }

    public async Task CloseAsync(Guid pollId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.CreatePolls);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var poll = await LoadPollAsync(db, pollId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, poll.Player!);
        if (poll.IsOpen(DateTime.Now))
        {
            poll.ClosedAt = DateTime.Now;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task DeleteAsync(Guid pollId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.CreatePolls);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var poll = await LoadPollAsync(db, pollId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, poll.Player!);
        db.Polls.Remove(poll); // choix et votes suivent en cascade
        await db.SaveChangesAsync(cancellationToken);
    }

    // Notification au joueur quand un sondage visible est publie (best effort)
    private async Task NotifyPlayerQuietlyAsync(VisionDbContext db, Poll poll,
        CancellationToken cancellationToken)
    {
        if (_notifications == null) return;
        try
        {
            var account = await db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.PlayerId == poll.PlayerId && u.Role == UserRole.Player && u.IsActive,
                    cancellationToken);
            if (account == null) return;

            var body = poll.Question.Length > 180
                ? poll.Question[..180] + "..."
                : poll.Question;
            await _notifications.CreateAsync(new NotificationCreateRequest(
                account.Id,
                NotificationType.PollOpened,
                "Nouveau sondage",
                $"Votre entraîneur vous pose une question : {body}",
                NotificationPriority.Normal,
                NotificationTargetKind.Poll,
                poll.Id,
                $"poll-published:{poll.Id}",
                _user.UserId), cancellationToken);
        }
        catch (OperationCanceledException) { throw; }
        catch { /* le sondage est deja enregistre */ }
    }

    private static async Task<Player> LoadPlayerAsync(VisionDbContext db, Guid playerId,
        CancellationToken cancellationToken) =>
        await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId, cancellationToken)
        ?? throw new InvalidOperationException("Joueur introuvable.");

    private static async Task<Poll> LoadPollAsync(VisionDbContext db, Guid pollId,
        CancellationToken cancellationToken) =>
        await db.Polls.Include(p => p.Player).Include(p => p.Options)
            .FirstOrDefaultAsync(p => p.Id == pollId, cancellationToken)
        ?? throw new InvalidOperationException("Sondage introuvable.");

    private static async Task<List<Poll>> LoadPollsAsync(VisionDbContext db,
        System.Linq.Expressions.Expression<Func<Poll, bool>> filter, CancellationToken cancellationToken) =>
        await db.Polls.AsNoTracking()
            .Include(p => p.Player)
            .Include(p => p.Options)
            .Where(filter)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

    // Agregats par sondage : comptages seulement, aucun votant expose
    private async Task<List<PollInfo>> BuildInfosAsync(VisionDbContext db, List<Poll> polls,
        CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var pollIds = polls.Select(p => p.Id).ToList();
        var votes = pollIds.Count == 0
            ? []
            : await db.PollVotes.AsNoTracking()
                .Where(v => pollIds.Contains(v.PollId))
                .Select(v => new { v.PollId, v.OptionId, v.VoterId })
                .ToListAsync(cancellationToken);

        var infos = new List<PollInfo>();
        foreach (var poll in polls)
        {
            var pollVotes = votes.Where(v => v.PollId == poll.Id).ToList();
            var total = pollVotes.Count;
            var results = poll.Options
                .OrderBy(o => o.SortOrder)
                .Select(o =>
                {
                    var count = pollVotes.Count(v => v.OptionId == o.Id);
                    return new PollOptionResult(o.Id, o.Label, count,
                        total == 0 ? 0 : Math.Round(count * 100.0 / total, 1));
                })
                .ToList();

            string consensus;
            if (total == 0)
            {
                consensus = "Aucun vote pour le moment.";
            }
            else
            {
                var top = results.OrderByDescending(r => r.Votes).First();
                var word = top.Votes == 1 ? "vote" : "votes";
                consensus = $"{top.Votes} {word} sur {total} pour {top.Label}";
            }

            var mine = pollVotes.FirstOrDefault(v => v.VoterId == _user.UserId);
            var open = poll.IsOpen(now);
            infos.Add(new PollInfo(
                poll.Id,
                poll.PlayerId,
                poll.Player?.FullName ?? "",
                poll.Question,
                poll.CreatedAt,
                poll.ClosesAt,
                poll.VisibleToPlayer,
                poll.IsAnonymous,
                open,
                !open,
                poll.Options.OrderBy(o => o.SortOrder).Select(o => new PollOptionInfo(o.Id, o.Label)).ToList(),
                results,
                total,
                consensus,
                mine?.OptionId));
        }
        return infos;
    }
}
