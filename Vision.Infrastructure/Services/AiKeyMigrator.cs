using Vision.Application.Abstractions;

namespace Vision.Infrastructure.Services;

// Migration silencieuse au demarrage : l'ancienne cle unique ai.apiKey
// devient la cle Anthropic, puis l'ancienne entree est supprimee.
public static class AiKeyMigrator
{
    public static async Task MigrateAsync(ISecretStore secrets, CancellationToken cancellationToken = default)
    {
        var legacy = await secrets.GetAsync(SecretKeys.AiApiKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(legacy)) return;

        if (!await secrets.ContainsAsync(SecretKeys.AnthropicApiKey, cancellationToken))
            await secrets.SetAsync(SecretKeys.AnthropicApiKey, legacy, cancellationToken);
        await secrets.RemoveAsync(SecretKeys.AiApiKey, cancellationToken);
    }
}
