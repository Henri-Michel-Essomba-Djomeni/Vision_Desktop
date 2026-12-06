using Vision.Domain.Enums;

namespace Vision.Application.Models;

// Filtres du centre de notifications
public enum NotificationFilter { All, Unread, Alerts }

// Demande de creation d'une notification (systeme ou envoi manuel)
public sealed record NotificationCreateRequest(
    Guid RecipientId,
    NotificationType Type,
    string Title,
    string Body,
    NotificationPriority Priority = NotificationPriority.Normal,
    NotificationTargetKind TargetKind = NotificationTargetKind.None,
    Guid? TargetId = null,
    string? DedupKey = null,
    Guid? SenderId = null,
    Guid? BatchId = null);

// Apercu avant envoi : nombre de destinataires reels vs joueurs sans compte
public sealed record NotificationSendPreview(int TotalPlayers, int PlayersWithAccount, int PlayersWithoutAccount);

// Resume d'un lot d'envoi pour l'historique
public sealed record NotificationSendBatchSummary(
    Guid BatchId,
    DateTime SentAt,
    string Title,
    string SenderName,
    Guid? SenderId,
    int RecipientCount,
    int ReadCount);
