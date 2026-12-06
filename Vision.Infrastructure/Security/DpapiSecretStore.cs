using System.Security.Cryptography;
using System.Text.Json;
using Vision.Application.Abstractions;

// DPAPI n'existe que sous Windows ; l'application cible est une application de bureau WPF.
#pragma warning disable CA1416

namespace Vision.Infrastructure.Security;

// Dictionnaire de secrets chiffre par DPAPI (portee CurrentUser).
// Le fichier par defaut est %LocalAppData%\Vision\secrets.bin ; le chemin est injectable pour les tests.
public sealed class DpapiSecretStore : ISecretStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public DpapiSecretStore(string? path = null) => _path = path ?? DefaultPath;

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vision", "secrets.bin");

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);
        var data = await ReadAsync(cancellationToken);
        return data.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value) ? value : null;
    }

    public async Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);
        ArgumentNullException.ThrowIfNull(value);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var data = await ReadCoreAsync(cancellationToken);
            data[key] = value;
            await WriteCoreAsync(data, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var data = await ReadCoreAsync(cancellationToken);
            if (data.Remove(key)) await WriteCoreAsync(data, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> ContainsAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);
        var data = await ReadAsync(cancellationToken);
        return data.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value);
    }

    private async Task<Dictionary<string, string>> ReadAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try { return await ReadCoreAsync(cancellationToken); }
        finally { _gate.Release(); }
    }

    private async Task<Dictionary<string, string>> ReadCoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path)) return new Dictionary<string, string>(StringComparer.Ordinal);

        try
        {
            var protectedBytes = await File.ReadAllBytesAsync(_path, cancellationToken);
            if (protectedBytes.Length == 0) return new Dictionary<string, string>(StringComparer.Ordinal);

            var plainBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
            var data = JsonSerializer.Deserialize<Dictionary<string, string>>(plainBytes, JsonOptions);
            return data ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is CryptographicException or JsonException
                                       or IOException or UnauthorizedAccessException)
        {
            // Aucun detail interne : le contenu chiffre ne doit jamais fuir
            throw new InvalidOperationException(
                "Le fichier de secrets est illisible pour cet utilisateur Windows.");
        }
    }

    private async Task WriteCoreAsync(Dictionary<string, string> data, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var plainBytes = JsonSerializer.SerializeToUtf8Bytes(data, JsonOptions);
        var protectedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);

        // Ecriture atomique : un fichier temporaire puis remplacement
        var tempPath = _path + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(tempPath, protectedBytes, cancellationToken);
            File.Move(tempPath, _path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* nettoyage au mieux */ }
        }
    }

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Cle de secret invalide.", nameof(key));
    }
}
