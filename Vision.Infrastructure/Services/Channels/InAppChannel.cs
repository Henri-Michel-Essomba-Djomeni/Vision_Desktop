using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Domain.Enums;

namespace Vision.Infrastructure.Services.Channels;

// Canal dans l'application : la notification persistee est elle-meme la livraison
public sealed class InAppChannel : INotificationChannel
{
    public NotificationChannel Channel => NotificationChannel.InApp;

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task<NotificationChannelResult> SendAsync(NotificationChannelMessage message,
        CancellationToken cancellationToken = default) => Task.FromResult(NotificationChannelResult.Ok());
}
