using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Lecture limitee au destinataire connecte ; envoi manuel garde par permission et portee
public class NotificationService : INotificationService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;

    public NotificationService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user)
    {
        _factory = factory;
        _user = user;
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
            NotificationFilter.Alerts => query.Where(n => n.Type != NotificationType.Message),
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
        NotificationTargetKind targetKind = NotificationTargetKind.None, Guid? targetId = null)
    {
        AccessGuard.EnsurePermission(_user, Permission.SendNotifications);
        if (_user.Role == UserRole.Player)
            throw new UnauthorizedAccessException("Un joueur ne peut pas envoyer de notifications.");
        if (playerIds.Count == 0) return 0;

        await using var db = await _factory.CreateDbContextAsync();
        var players = await db.Players.AsNoTracking()
            .Where(p => playerIds.Contains(p.Id)).ToListAsync();

        // Portee par poste : un coach ne peut ecrire qu'aux joueurs de son secteur
        foreach (var player in players)
        {
            if (!AccessGuard.CanViewPlayer(_user, player))
                throw new UnauthorizedAccessException("Portée de notification insuffisante pour ce joueur.");
        }

        var visibleIds = players.Select(p => p.Id).ToHashSet();
        var recipients = await db.Users.AsNoTracking()
            .Where(u => u.PlayerId != null && visibleIds.Contains(u.PlayerId.Value))
            .Select(u => u.Id).ToListAsync();

        var now = DateTime.Now;
        var created = 0;
        foreach (var recipientId in recipients)
        {
            var notification = new Notification
            {
                RecipientId = recipientId,
                Type = type,
                Title = title,
                Body = body,
                CreatedAt = now,
                Priority = NotificationPriority.Normal,
                TargetKind = targetKind,
                TargetId = targetId,
                DedupKey = $"send:{Guid.NewGuid()}"
            };
            notification.Deliveries.Add(new NotificationDelivery
            {
                Channel = NotificationChannel.InApp,
                Status = NotificationDeliveryStatus.Sent,
                SentAt = now
            });
            db.Notifications.Add(notification);
            created++;
        }

        if (created > 0) await db.SaveChangesAsync();
        return created;
    }
}
