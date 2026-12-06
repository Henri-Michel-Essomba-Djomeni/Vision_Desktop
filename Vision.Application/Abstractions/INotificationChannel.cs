using Vision.Application.Models;
using Vision.Domain.Enums;

namespace Vision.Application.Abstractions;

// Canal d'envoi ; NotificationService ecrit ensuite le statut dans NotificationDelivery
public interface INotificationChannel
{
    NotificationChannel Channel { get; }
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);
    Task<NotificationChannelResult> SendAsync(NotificationChannelMessage message,
        CancellationToken cancellationToken = default);
}
