using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Infrastructure.Security;

// Les tests DPAPI sont volontairement Windows-only (application de bureau WPF).
#pragma warning disable CA1416

namespace Vision.Tests;

// Verifie le stockage chiffre DPAPI : aller-retour, absence de jeton en clair,
// et message d'erreur sur lorsque le fichier vient d'un autre contexte.
public sealed class DpapiSecretStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(),
        $"vision-secrets-{Guid.NewGuid():N}.bin");

    public void Dispose()
    {
        try { if (File.Exists(_path)) File.Delete(_path); } catch { /* nettoyage au mieux */ }
    }

    [Fact]
    public async Task Round_trip_stores_reads_and_removes()
    {
        var store = new DpapiSecretStore(_path);

        await store.SetAsync(SecretKeys.TelegramBotToken, "123456:AAsecret");

        (await store.ContainsAsync(SecretKeys.TelegramBotToken)).Should().BeTrue();
        (await store.GetAsync(SecretKeys.TelegramBotToken)).Should().Be("123456:AAsecret");
        File.Exists(_path).Should().BeTrue();

        await store.RemoveAsync(SecretKeys.TelegramBotToken);

        (await store.ContainsAsync(SecretKeys.TelegramBotToken)).Should().BeFalse();
        (await store.GetAsync(SecretKeys.TelegramBotToken)).Should().BeNull();
    }

    [Fact]
    public async Task File_never_contains_the_plaintext_token()
    {
        const string token = "987654:ZZtopsecret";
        var store = new DpapiSecretStore(_path);

        await store.SetAsync(SecretKeys.TelegramBotToken, token);

        var bytes = await File.ReadAllBytesAsync(_path);
        var asText = Encoding.UTF8.GetString(bytes);

        // Le contenu chiffre ne doit jamais laisser apparaitre le jeton
        asText.Should().NotContain("ZZtopsecret");
        asText.Should().NotContain("987654");
    }

    [Fact]
    public async Task File_encrypted_with_another_entropy_is_unreadable_and_hides_the_secret()
    {
        // Simule un fichier produit dans un autre contexte utilisateur :
        // le deschiffrement avec la portee courante doit echouer proprement.
        const string token = "555555:YYtopsecret";
        var payload = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
        {
            [SecretKeys.TelegramBotToken] = token
        });
        var foreign = ProtectedData.Protect(payload, Encoding.UTF8.GetBytes("autre-utilisateur"),
            DataProtectionScope.CurrentUser);
        await File.WriteAllBytesAsync(_path, foreign);

        var store = new DpapiSecretStore(_path);

        var act = async () => await store.GetAsync(SecretKeys.TelegramBotToken);

        var exception = await act.Should().ThrowAsync<InvalidOperationException>();
        exception.Which.Message.Should().NotContain("YYtopsecret");
        exception.Which.Message.Should().NotContain("555555");
    }
}
