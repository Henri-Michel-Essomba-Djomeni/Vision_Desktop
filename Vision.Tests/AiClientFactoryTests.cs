using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Choix du fournisseur et repli de la factory, migration de l'ancienne cle API
public sealed class AiClientFactoryTests
{
    private static AiClientFactory CreateFactory(FakeSecrets secrets, FakeAppSettings settings, Guid userId)
    {
        var user = new User { Id = userId, Username = "admin", DisplayName = "Admin", Role = UserRole.Admin, IsActive = true };
        var current = new FakeCurrentUser(user);
        return new AiClientFactory(current, settings, secrets,
            new AnthropicClient(secrets, new HttpClient()), new GeminiClient(secrets, new HttpClient()));
    }

    [Fact]
    public async Task Resolve_UsesConfiguredProvider_WithFallbackWhenEnabled()
    {
        var userId = Guid.NewGuid();
        var secrets = new FakeSecrets();
        secrets.Set(SecretKeys.AnthropicApiKey, "sk-ant");
        secrets.Set(SecretKeys.GeminiApiKey, "sk-gem");
        var settings = new FakeAppSettings();
        settings.Set(userId, AiSettingKeys.Provider, "Gemini");
        settings.Set(userId, AiSettingKeys.FallbackEnabled, "true");
        settings.Set(userId, AiSettingKeys.PrivacyKey(AiProvider.Anthropic), "true");
        settings.Set(userId, AiSettingKeys.PrivacyKey(AiProvider.Gemini), "true");

        var selection = await CreateFactory(secrets, settings, userId).ResolveAsync();

        selection.Should().NotBeNull();
        selection!.Provider.Should().Be(AiProvider.Gemini);
        selection.Client.Should().BeOfType<GeminiClient>();
        selection.FallbackProvider.Should().Be(AiProvider.Anthropic);
        selection.FallbackClient.Should().BeOfType<AnthropicClient>();
    }

    [Fact]
    public async Task Resolve_NoFallback_WhenDisabledOrOtherNotConfiguredOrNoPrivacy()
    {
        var userId = Guid.NewGuid();
        var secrets = new FakeSecrets();
        secrets.Set(SecretKeys.AnthropicApiKey, "sk-ant");
        var settings = new FakeAppSettings();
        settings.Set(userId, AiSettingKeys.FallbackEnabled, "true");
        settings.Set(userId, AiSettingKeys.PrivacyAccepted, "true"); // legacy Anthropic

        var factory = CreateFactory(secrets, settings, userId);
        var selection = await factory.ResolveAsync();

        selection.Should().NotBeNull();
        selection!.Provider.Should().Be(AiProvider.Anthropic);
        selection.FallbackClient.Should().BeNull("Gemini n'a pas de cle");

        settings.Set(userId, AiSettingKeys.FallbackEnabled, "false");
        secrets.Set(SecretKeys.GeminiApiKey, "sk-gem");
        selection = await factory.ResolveAsync();
        selection!.FallbackClient.Should().BeNull("repli desactive");

        settings.Set(userId, AiSettingKeys.FallbackEnabled, "true");
        selection = await factory.ResolveAsync();
        selection!.FallbackClient.Should().BeNull("Gemini sans avis de confidentialite accepte");
    }

    [Fact]
    public async Task Resolve_ReturnsNull_WhenActiveNotConfigured()
    {
        var factory = CreateFactory(new FakeSecrets(), new FakeAppSettings(), Guid.NewGuid());
        (await factory.ResolveAsync()).Should().BeNull();
        (await factory.IsConfiguredAsync(AiProvider.Gemini)).Should().BeFalse();
    }

    [Fact]
    public async Task Privacy_LegacyAcceptanceCountsForAnthropicOnly()
    {
        var userId = Guid.NewGuid();
        var settings = new FakeAppSettings();
        settings.Set(userId, AiSettingKeys.PrivacyAccepted, "true");
        var factory = CreateFactory(new FakeSecrets(), settings, userId);

        (await factory.PrivacyAcceptedAsync(AiProvider.Anthropic)).Should().BeTrue();
        (await factory.PrivacyAcceptedAsync(AiProvider.Gemini)).Should().BeFalse();
    }

    [Fact]
    public async Task KeyMigration_CopiesLegacyToAnthropic_ThenRemovesLegacy()
    {
        var secrets = new FakeSecrets();
        secrets.Set(SecretKeys.AiApiKey, "sk-legacy");

        await AiKeyMigrator.MigrateAsync(secrets);

        (await secrets.GetAsync(SecretKeys.AnthropicApiKey)).Should().Be("sk-legacy");
        (await secrets.ContainsAsync(SecretKeys.AiApiKey)).Should().BeFalse();
    }

    [Fact]
    public async Task KeyMigration_KeepsExistingAnthropicKey_AndRemovesLegacy()
    {
        var secrets = new FakeSecrets();
        secrets.Set(SecretKeys.AiApiKey, "sk-legacy");
        secrets.Set(SecretKeys.AnthropicApiKey, "sk-new");

        await AiKeyMigrator.MigrateAsync(secrets);

        (await secrets.GetAsync(SecretKeys.AnthropicApiKey)).Should().Be("sk-new");
        (await secrets.ContainsAsync(SecretKeys.AiApiKey)).Should().BeFalse();
    }

    private sealed class FakeSecrets : ISecretStore
    {
        private readonly Dictionary<string, string> _values = [];
        public void Set(string key, string value) => _values[key] = value;
        public Task<string?> GetAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);
        public Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
        {
            _values[key] = value;
            return Task.CompletedTask;
        }
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            _values.Remove(key);
            return Task.CompletedTask;
        }
        public Task<bool> ContainsAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_values.ContainsKey(key));
    }

    private sealed class FakeAppSettings : IAppSettingService
    {
        private readonly Dictionary<(Guid, string), string?> _values = [];
        public void Set(Guid userId, string key, string? value) => _values[(userId, key)] = value;
        public Task<string?> GetAsync(Guid userId, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_values.TryGetValue((userId, key), out var value) ? value : null);
        public Task SetAsync(Guid userId, string key, string value, CancellationToken cancellationToken = default)
        {
            _values[(userId, key)] = value;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCurrentUser(User user) : ICurrentUserContext
    {
        private readonly PermissionService _permissions = new();
        public User? CurrentUser => user;
        public bool IsAuthenticated => true;
        public Guid UserId => user.Id;
        public UserRole Role => user.Role;
        public Guid? PlayerId => user.PlayerId;
        public bool Can(Permission permission) => _permissions.Can(user.Role, permission);
        public IReadOnlySet<Position> AllowedPositions() => _permissions.AllowedPositions(user.Role);
        public event EventHandler? Changed { add { } remove { } }
        public void SetUser(User? value) { }
    }
}
