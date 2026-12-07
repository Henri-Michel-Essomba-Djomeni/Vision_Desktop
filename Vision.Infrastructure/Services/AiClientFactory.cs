using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;

namespace Vision.Infrastructure.Services;

// Resoud le fournisseur actif (Ai.Provider) et prepare le repli unique vers
// l'autre fournisseur si le reglage l'autorise et si son avis de
// confidentialite a ete accepte.
public sealed class AiClientFactory : IAiClientFactory
{
    private readonly ICurrentUserContext _user;
    private readonly IAppSettingService _appSettings;
    private readonly ISecretStore _secrets;
    private readonly AnthropicClient _anthropic;
    private readonly GeminiClient _gemini;

    public AiClientFactory(ICurrentUserContext user, IAppSettingService appSettings, ISecretStore secrets,
        AnthropicClient anthropic, GeminiClient gemini)
    {
        _user = user;
        _appSettings = appSettings;
        _secrets = secrets;
        _anthropic = anthropic;
        _gemini = gemini;
    }

    public IAiClient GetClient(AiProvider provider) => provider switch
    {
        AiProvider.Gemini => _gemini,
        _ => _anthropic
    };

    public string SecretKeyFor(AiProvider provider) => provider switch
    {
        AiProvider.Gemini => SecretKeys.GeminiApiKey,
        _ => SecretKeys.AnthropicApiKey
    };

    public async Task<bool> IsConfiguredAsync(AiProvider provider, CancellationToken cancellationToken = default) =>
        await _secrets.ContainsAsync(SecretKeyFor(provider), cancellationToken);

    public async Task<AiProvider> GetActiveProviderAsync(CancellationToken cancellationToken = default)
    {
        if (_user.UserId == Guid.Empty) return AiProvider.Anthropic;
        var raw = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.Provider, cancellationToken);
        return Enum.TryParse<AiProvider>(raw, ignoreCase: true, out var provider)
            ? provider
            : AiProvider.Anthropic;
    }

    public async Task<AiProviderSelection?> ResolveAsync(CancellationToken cancellationToken = default)
    {
        var active = await GetActiveProviderAsync(cancellationToken);
        if (!await IsConfiguredAsync(active, cancellationToken))
            return null;

        AiProvider? fallbackProvider = null;
        IAiClient? fallbackClient = null;

        var fallbackEnabled = _user.UserId != Guid.Empty &&
            await _appSettings.GetAsync(_user.UserId, AiSettingKeys.FallbackEnabled, cancellationToken) == "true";
        if (fallbackEnabled)
        {
            var other = active == AiProvider.Anthropic ? AiProvider.Gemini : AiProvider.Anthropic;
            if (await IsConfiguredAsync(other, cancellationToken) &&
                await PrivacyAcceptedAsync(other, cancellationToken))
            {
                fallbackProvider = other;
                fallbackClient = GetClient(other);
            }
        }

        return new AiProviderSelection(active, GetClient(active), fallbackProvider, fallbackClient);
    }

    // Modele configure pour ce fournisseur (ancienne cle Ai.Model toleree pour Anthropic)
    public async Task<string> GetModelAsync(AiProvider provider, CancellationToken cancellationToken = default)
    {
        if (_user.UserId != Guid.Empty)
        {
            var configured = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.ModelKey(provider), cancellationToken);
            if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();
            if (provider == AiProvider.Anthropic)
            {
                var legacy = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.Model, cancellationToken);
                if (!string.IsNullOrWhiteSpace(legacy)) return legacy.Trim();
            }
        }
        return AiSettingKeys.DefaultModelFor(provider);
    }

    // Avis accepte pour ce fournisseur (ancienne cle globale toleree pour Anthropic)
    public async Task<bool> PrivacyAcceptedAsync(AiProvider provider, CancellationToken cancellationToken = default)
    {
        if (_user.UserId == Guid.Empty) return false;
        if (await _appSettings.GetAsync(_user.UserId, AiSettingKeys.PrivacyKey(provider), cancellationToken) == "true")
            return true;
        return provider == AiProvider.Anthropic &&
               await _appSettings.GetAsync(_user.UserId, AiSettingKeys.PrivacyAccepted, cancellationToken) == "true";
    }
}
