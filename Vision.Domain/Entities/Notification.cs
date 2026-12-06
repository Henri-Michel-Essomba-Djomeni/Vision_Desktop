using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

// Notification destinee a un utilisateur ; DedupKey evite les doublons par destinataire
public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecipientId { get; set; }
    public User? Recipient { get; set; }
    public Guid? SenderId { get; set; }
    public User? Sender { get; set; }
    public Guid BatchId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
    public NotificationPriority Priority { get; set; } = NotificationPriority.Normal;
    public NotificationTargetKind TargetKind { get; set; } = NotificationTargetKind.None;
    public Guid? TargetId { get; set; }
    public string DedupKey { get; set; } = "";
    public List<NotificationDelivery> Deliveries { get; set; } = new();
}

// Statut d'envoi par canal (InApp toujours actif, Telegram/Email en phase ulterieure)
public class NotificationDelivery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NotificationId { get; set; }
    public Notification? Notification { get; set; }
    public NotificationChannel Channel { get; set; }
    public NotificationDeliveryStatus Status { get; set; } = NotificationDeliveryStatus.Pending;
    public DateTime? SentAt { get; set; }
    public string? Error { get; set; }
}
