using Vision.Application.Models;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Application.Abstractions;

// Centre de notifications : lecture limitee a l'utilisateur courant,
// envoi reserve aux roles ayant SendNotifications et a leur portee.
public interface INotificationService
{
    // Creation systeme (generateur). Retourne null si la DedupKey existe deja.
    Task<Notification?> CreateAsync(NotificationCreateRequest request, CancellationToken cancellationToken = default);

    // Notifications du destinataire connecte, filtrees (toutes / non lues / alertes) et par type.
    Task<IReadOnlyList<Notification>> GetForUserAsync(NotificationFilter filter = NotificationFilter.All,
        NotificationType? type = null);

    Task<int> CountUnreadAsync();
    Task MarkReadAsync(Guid notificationId);
    Task MarkAllReadAsync();

    // Envoi manuel aux joueurs : exige SendNotifications et respecte la portee par poste.
    Task<int> SendToPlayersAsync(IReadOnlyCollection<Guid> playerIds, string title, string body,
        NotificationType type = NotificationType.Message,
        NotificationTargetKind targetKind = NotificationTargetKind.None, Guid? targetId = null,
        NotificationPriority priority = NotificationPriority.Normal);

    // Envoi multi-canaux : l'in-app reussit toujours, Telegram peut echouer sans bloquer
    Task<NotificationSendResult> SendToPlayersWithChannelsAsync(
        IReadOnlyCollection<Guid> playerIds, string title, string body,
        NotificationChannelOptions channels,
        NotificationType type = NotificationType.Message,
        NotificationTargetKind targetKind = NotificationTargetKind.None, Guid? targetId = null,
        NotificationPriority priority = NotificationPriority.Normal,
        CancellationToken cancellationToken = default);

    // Apercu (comptes manquants et comptes Telegram non lies) sans creer de notification
    Task<NotificationSendPreview> PreviewSendToPlayersAsync(IReadOnlyCollection<Guid> playerIds,
        bool includeTelegram = false);

    // Historique des envois regroupes par lot (Admin/HeadCoach = tous, sinon les siens)
    Task<IReadOnlyList<NotificationSendBatchSummary>> GetSentBatchesAsync();
}
