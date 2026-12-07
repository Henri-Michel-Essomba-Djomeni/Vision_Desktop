namespace Vision.Application.Abstractions;

// Connexion YouTube (OAuth bureau + PKCE) et fourniture de jetons d'acces.
public interface IYouTubeAuthService
{
    Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default);
    Task<bool> IsConnectedAsync(CancellationToken cancellationToken = default);
    Task<string?> GetChannelNameAsync(CancellationToken cancellationToken = default);

    // Ouvre le navigateur, attend la redirection locale et stocke le jeton d'actualisation.
    Task<string> ConnectAsync(IProgress<string>? steps = null, CancellationToken cancellationToken = default);

    Task DisconnectAsync(CancellationToken cancellationToken = default);

    // Jeton d'acces valide ; forceRefresh ignore et renouvelle le cache.
    Task<string> GetAccessTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default);
}
