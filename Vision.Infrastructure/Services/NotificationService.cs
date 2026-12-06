using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;
using Vision.Infrastructure.Services.Channels;

namespace Vision.Infrastructure.Services;

// Lecture limitee au destinataire connecte ; envoi manuel garde par permission et portee
public class NotificationService : INotificationService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IReadOnlyDictionary<NotificationChannel, INotificationChannel> _channels;

    public NotificationService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IEnumerable<INotificationChannel>? channels = null)
    {
        _factory = factory;
        _user = user;
        _channels = (channels ?? new INotificationChannel[] { new InAppChannel() })
            .ToDictionary(c => c.Channel);
    }

    public async Task<Notification?> CreateAsync(NotificationCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        var dedupKey = string.IsNullOrWhiteSpace(request.DedupKey) ? $"notif:{Guid.NewGuid()}" : request.DedupKey;

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var exists = await db.Notifications.AnyAsync(n =>
            n.RecipientId == request.RecipientId && n.DedupKey == dedupKey, cancellationToken);
        if (exists) return null;

        var notification = new Notification
        {
            RecipientId = request.RecipientId,
            SenderId = request.SenderId,
            BatchId = request.BatchId ?? Guid.NewGuid(),
            Type = request.Type,
            Title = request.Title,
            Body = request.Body,
            CreatedAt = DateTime.Now,
            Priority = request.Priority,
            TargetKind = request.TargetKind,
            TargetId = request.TargetId,
            DedupKey = dedupKey
        };
        notification.Deliveries.Add(new NotificationDelivery
        {
            Channel = NotificationChannel.InApp,
            Status = NotificationDeliveryStatus.Sent,
            SentAt = DateTime.Now
        });

        db.Notifications.Add(notification);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Course entre deux generations : la DedupKey unique a deja gagne
            return null;
        }
        return notification;
    }

    public async Task<IReadOnlyList<Notification>> GetForUserAsync(NotificationFilter filter = NotificationFilter.All,
        NotificationType? type = null)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.Notifications.AsNoTracking().Where(n => n.RecipientId == _user.UserId);

        query = filter switch
        {
            NotificationFilter.Unread => query.Where(n => n.ReadAt == null),
            // Alertes = alertes automatiques ; les envois manuels ne sont pas des alertes
            NotificationFilter.Alerts => query.Where(n => n.SenderId == null && n.Type != NotificationType.Message),
            _ => query
        };
        if (type.HasValue) query = query.Where(n => n.Type == type.Value);

        return await query.OrderByDescending(n => n.CreatedAt).ToListAsync();
    }

    public async Task<int> CountUnreadAsync()
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Notifications.CountAsync(n => n.RecipientId == _user.UserId && n.ReadAt == null);
    }

    public async Task MarkReadAsync(Guid notificationId)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId)
                          ?? throw new InvalidOperationException("Notification introuvable.");

        // Un utilisateur ne marque que ses propres notifications
        if (notification.RecipientId != _user.UserId)
            throw new UnauthorizedAccessException("Accès refusé à cette notification.");

        if (notification.ReadAt == null)
        {
            notification.ReadAt = DateTime.Now;
            await db.SaveChangesAsync();
        }
    }

    public async Task MarkAllReadAsync()
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();
        var now = DateTime.Now;
        await db.Notifications
            .Where(n => n.RecipientId == _user.UserId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now));
    }

    public async Task<int> SendToPlayersAsync(IReadOnlyCollection<Guid> playerIds, string title, string body,
        NotificationType type = NotificationType.Message,
        NotificationTargetKind targetKind = NotificationTargetKind.None, Guid? targetId = null,
        NotificationPriority priority = NotificationPriority.Normal)
    {
        var result = await SendToPlayersWithChannelsAsync(playerIds, title, body,
            NotificationChannelOptions.InAppOnly, type, targetKind, targetId, priority);
        return result.InAppCount;
    }

    public async Task<NotificationSendResult> SendToPlayersWithChannelsAsync(
        IReadOnlyCollection<Guid> playerIds, string title, string body,
        NotificationChannelOptions channels,
        NotificationType type = NotificationType.Message,
        NotificationTargetKind targetKind = NotificationTargetKind.None, Guid? targetId = null,
        NotificationPriority priority = NotificationPriority.Normal,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.SendNotifications);
        if (_user.Role == UserRole.Player)
            throw new UnauthorizedAccessException("Un joueur ne peut pas envoyer de notifications.");
        ValidateContent(title, body);
        if (playerIds.Count == 0)
            return new NotificationSendResult(0, 0, 0, 0, null);

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var players = await LoadVisiblePlayersAsync(db, playerIds);

        var visibleIds = players.Select(p => p.Id).ToHashSet();
        var recipients = await db.Users.AsNoTracking()
            .Where(u => u.PlayerId != null && visibleIds.Contains(u.PlayerId.Value))
            .Select(u => new Recipient(u.Id, u.TelegramChatId))
            .ToListAsync(cancellationToken);

        // Le canal Telegram n'est tente que s'il est disponible (jeton present)
        var telegramRequested = channels.Telegram;
        INotificationChannel? telegramChannel = null;
        var telegramAvailable = telegramRequested &&
                                _channels.TryGetValue(NotificationChannel.Telegram, out telegramChannel) &&
                                await telegramChannel!.IsAvailableAsync(cancellationToken);

        var missingTelegram = telegramRequested
            ? recipients.Count(r => string.IsNullOrWhiteSpace(r.TelegramChatId))
            : 0;

        var now = DateTime.Now;
        var batchId = Guid.NewGuid();
        var trimmedTitle = title.Trim();
        var trimmedBody = body.Trim();
        var pendingTelegram = new List<(NotificationDelivery Delivery, string ChatId)>();
        var created = 0;

        foreach (var recipient in recipients)
        {
            var notification = new Notification
            {
                RecipientId = recipient.Id,
                SenderId = _user.UserId,
                BatchId = batchId,
                Type = type,
                Title = trimmedTitle,
                Body = trimmedBody,
                CreatedAt = now,
                Priority = priority,
                TargetKind = targetKind,
                TargetId = targetId,
                DedupKey = $"send:{batchId}:{recipient.Id}"
            };

            if (channels.InApp)
            {
                notification.Deliveries.Add(new NotificationDelivery
                {
                    Channel = NotificationChannel.InApp,
                    Status = NotificationDeliveryStatus.Sent,
                    SentAt = now
                });
            }

            if (telegramRequested)
            {
                var hasChat = !string.IsNullOrWhiteSpace(recipient.TelegramChatId);
                var delivery = new NotificationDelivery
                {
                    Channel = NotificationChannel.Telegram,
                    Status = telegramAvailable && hasChat
                        ? NotificationDeliveryStatus.Pending
                        : NotificationDeliveryStatus.Failed,
                    Error = !telegramAvailable
                        ? "Le canal Telegram n'est pas configuré."
                        : !hasChat
                            ? "Le joueur n'a pas lié son compte Telegram."
                            : null
                };
                notification.Deliveries.Add(delivery);
                if (delivery.Status == NotificationDeliveryStatus.Pending)
                    pendingTelegram.Add((delivery, recipient.TelegramChatId!));
            }

            db.Notifications.Add(notification);
            created++;
        }

        if (created == 0)
            return new NotificationSendResult(0, 0, 0, missingTelegram, null);

        await db.SaveChangesAsync(cancellationToken);

        var telegramSent = 0;
        var telegramFailed = 0;
        string? telegramError = null;

        if (telegramRequested)
        {
            if (!telegramAvailable)
            {
                telegramFailed = recipients.Count;
                telegramError = "Le canal Telegram n'est pas configuré.";
            }
            else
            {
                var tasks = pendingTelegram.Select(async item =>
                {
                    var result = await telegramChannel!.SendAsync(
                        new NotificationChannelMessage(trimmedTitle, trimmedBody, item.ChatId),
                        cancellationToken);

                    if (result.Success)
                    {
                        item.Delivery.Status = NotificationDeliveryStatus.Sent;
                        item.Delivery.SentAt = DateTime.Now;
                        Interlocked.Increment(ref telegramSent);
                    }
                    else
                    {
                        item.Delivery.Status = NotificationDeliveryStatus.Failed;
                        item.Delivery.Error = TelegramRedaction.Redact(result.Error);
                        Interlocked.Increment(ref telegramFailed);
                        Interlocked.CompareExchange(ref telegramError, item.Delivery.Error, null);
                    }
                });

                try { await Task.WhenAll(tasks); }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    // Une defaillance Telegram ne doit jamais annuler l'envoi dans l'application
                    telegramError ??= TelegramRedaction.Redact(ex.Message);
                }

                await db.SaveChangesAsync(cancellationToken);
            }
        }

        return new NotificationSendResult(created, telegramSent, telegramFailed,
            missingTelegram, telegramError);
    }

    public async Task<NotificationSendPreview> PreviewSendToPlayersAsync(IReadOnlyCollection<Guid> playerIds,
        bool includeTelegram = false)
    {
        AccessGuard.EnsurePermission(_user, Permission.SendNotifications);
        if (playerIds.Count == 0) return new NotificationSendPreview(0, 0, 0);

        await using var db = await _factory.CreateDbContextAsync();
        var players = await LoadVisiblePlayersAsync(db, playerIds);

        var visibleIds = players.Select(p => p.Id).ToHashSet();
        var telegramChatIds = await db.Users.AsNoTracking()
            .Where(u => u.PlayerId != null && visibleIds.Contains(u.PlayerId.Value))
            .Select(u => u.TelegramChatId)
            .ToListAsync();

        var telegramConfigured = includeTelegram &&
                                 _channels.TryGetValue(NotificationChannel.Telegram, out var telegramChannel) &&
                                 await telegramChannel!.IsAvailableAsync();
        var withoutTelegram = telegramConfigured
            ? telegramChatIds.Count(chatId => string.IsNullOrWhiteSpace(chatId))
            : 0;

        var total = players.Count;
        var withAccount = telegramChatIds.Count;
        return new NotificationSendPreview(total, withAccount,
            Math.Max(0, total - withAccount), withoutTelegram, telegramConfigured);
    }

    public async Task<IReadOnlyList<NotificationSendBatchSummary>> GetSentBatchesAsync()
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync();

        // Un utilisateur ne voit que ses envois ; Admin et HeadCoach voient tout
        var query = db.Notifications.AsNoTracking()
            .Where(n => n.SenderId != null && n.BatchId != Guid.Empty);
        if (_user.Role != UserRole.Admin && _user.Role != UserRole.HeadCoach)
            query = query.Where(n => n.SenderId == _user.UserId);

        var rows = await query
            .Select(n => new { n.BatchId, n.CreatedAt, n.Title, n.SenderId, n.ReadAt })
            .ToListAsync();

        var senderIds = rows.Select(r => r.SenderId!.Value).Distinct().ToList();
        var senderNames = await db.Users.AsNoTracking()
            .Where(u => senderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        return rows
            .GroupBy(r => r.BatchId)
            .Select(g => new NotificationSendBatchSummary(
                g.Key,
                g.Min(r => r.CreatedAt),
                g.Select(r => r.Title).FirstOrDefault() ?? "",
                g.Select(r => r.SenderId).FirstOrDefault() is Guid sid && senderNames.TryGetValue(sid, out var name)
                    ? name : "—",
                g.Select(r => r.SenderId).FirstOrDefault(),
                g.Count(),
                g.Count(r => r.ReadAt != null)))
            .OrderByDescending(b => b.SentAt)
            .ToList();
    }

    private sealed record Recipient(Guid Id, string? TelegramChatId);

    // Charge les joueurs demandes et refuse tout destinataire hors portee du role
    private async Task<List<Player>> LoadVisiblePlayersAsync(VisionDbContext db, IReadOnlyCollection<Guid> playerIds)
    {
        var players = await db.Players.AsNoTracking()
            .Where(p => playerIds.Contains(p.Id)).ToListAsync();

        foreach (var player in players)
        {
            if (!AccessGuard.CanViewPlayer(_user, player))
                throw new UnauthorizedAccessException("Portée de notification insuffisante pour ce joueur.");
        }
        return players;
    }

    // Limites metier : titre 80 caracteres, message 500
    private static void ValidateContent(string title, string body)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("Le titre est obligatoire.");
        if (title.Trim().Length > 80)
            throw new InvalidOperationException("Le titre ne doit pas dépasser 80 caractères.");
        if (string.IsNullOrWhiteSpace(body))
            throw new InvalidOperationException("Le message est obligatoire.");
        if (body.Trim().Length > 500)
            throw new InvalidOperationException("Le message ne doit pas dépasser 500 caractères.");
    }
}
