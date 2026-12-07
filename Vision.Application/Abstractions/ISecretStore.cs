namespace Vision.Application.Abstractions;

// Cles de secrets stockees localement (jamais en clair dans le depot)
public static class SecretKeys
{
    public const string TelegramBotToken = "telegram.botToken";
    public const string AiApiKey = "ai.apiKey"; // ancienne cle, migree vers Anthropic au demarrage
    public const string AnthropicApiKey = "ai.anthropic.apiKey";
    public const string GeminiApiKey = "ai.gemini.apiKey";
    public const string YouTubeClientId = "youtube.clientId";
    public const string YouTubeClientSecret = "youtube.clientSecret";
    public const string YouTubeRefreshToken = "youtube.refreshToken";
    public const string YouTubeApiKey = "youtube.apiKey";
}

// Stockage local chiffre : l'implementation DPAPI vit dans Infrastructure
public interface ISecretStore
{
    Task<string?> GetAsync(string key, CancellationToken cancellationToken = default);
    Task SetAsync(string key, string value, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
    Task<bool> ContainsAsync(string key, CancellationToken cancellationToken = default);
}
