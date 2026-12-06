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
    string? DedupKey = null);
