using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Choisit le client IA selon le fournisseur actif configure par l'utilisateur,
// avec repli unique vers l'autre fournisseur si le reglage l'autorise.
public interface IAiClientFactory
{
    Task<AiProviderSelection?> ResolveAsync(CancellationToken cancellationToken = default);
    Task<bool> IsConfiguredAsync(AiProvider provider, CancellationToken cancellationToken = default);
    Task<bool> PrivacyAcceptedAsync(AiProvider provider, CancellationToken cancellationToken = default);
    Task<string> GetModelAsync(AiProvider provider, CancellationToken cancellationToken = default);
    IAiClient GetClient(AiProvider provider);
    string SecretKeyFor(AiProvider provider);
}
