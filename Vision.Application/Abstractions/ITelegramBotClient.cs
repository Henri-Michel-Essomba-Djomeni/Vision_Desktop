using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Client minimal de l'API Bot Telegram. Aucune exception ne contient le jeton.
public interface ITelegramBotClient
{
    Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default);
    Task<TelegramBotInfo> GetMeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long offset, CancellationToken cancellationToken = default);
    Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default);
}
