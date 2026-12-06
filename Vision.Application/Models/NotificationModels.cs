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

// Apercu avant envoi : comptes manquants et, si demande, comptes Telegram non lies
public sealed record NotificationSendPreview(
    int TotalPlayers,
    int PlayersWithAccount,
    int PlayersWithoutAccount,
    int PlayersWithoutTelegram = 0,
    bool TelegramConfigured = false);

// Resume d'un lot d'envoi pour l'historique
public sealed record NotificationSendBatchSummary(
    Guid BatchId,
    DateTime SentAt,
    string Title,
    string SenderName,
    Guid? SenderId,
    int RecipientCount,
    int ReadCount);
