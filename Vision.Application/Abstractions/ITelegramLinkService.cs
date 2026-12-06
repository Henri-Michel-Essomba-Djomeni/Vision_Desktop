using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Liaison d'un compte Telegram par code /start CODE
public interface ITelegramLinkService
{
    Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default);
    Task<string?> GetBotUsernameAsync(CancellationToken cancellationToken = default);
    Task<TelegramLinkCode> CreateCodeAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<TelegramLinkStatus> PollAsync(Guid userId, string code, CancellationToken cancellationToken = default);
    Task UnlinkAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> IsLinkedAsync(Guid userId, CancellationToken cancellationToken = default);
}
