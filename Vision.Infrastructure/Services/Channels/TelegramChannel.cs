using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Domain.Enums;

namespace Vision.Infrastructure.Services.Channels;

// Envoi Telegram en texte brut ; les erreurs sont nettoyees avant stockage
public sealed class TelegramChannel : INotificationChannel
{
    private readonly ITelegramBotClient _client;

    public TelegramChannel(ITelegramBotClient client) => _client = client;

    public NotificationChannel Channel => NotificationChannel.Telegram;

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) =>
        _client.IsConfiguredAsync(cancellationToken);

    public async Task<NotificationChannelResult> SendAsync(NotificationChannelMessage message,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.TelegramChatId))
            return NotificationChannelResult.Fail("Le joueur n'a pas lié son compte Telegram.");

        try
        {
            if (!await _client.IsConfiguredAsync(cancellationToken))
                return NotificationChannelResult.Fail("Le canal Telegram n'est pas configuré.");

            // Texte brut volontairement : aucun parse_mode
            await _client.SendMessageAsync(message.TelegramChatId,
                $"{message.Title}\n\n{message.Body}", cancellationToken);
            return NotificationChannelResult.Ok();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Le client renvoie deja des messages surs ; on masque tout de meme un eventuel jeton
            return NotificationChannelResult.Fail(TelegramRedaction.Redact(ex.Message));
        }
    }
}
