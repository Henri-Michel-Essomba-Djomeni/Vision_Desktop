using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Sauvegarde coherente par VACUUM INTO (les secrets DPAPI sont hors base,
// jamais copies), restauration apres verification d'integrite avec
// sauvegarde automatique prealable, reinitialisation conserve les comptes
// staff et les parametres de scoring. Admin uniquement, tout est audite.
public sealed class DataBackupService : IDataBackupService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IAuditLogService? _audit;
    private readonly string _databasePath;

    public DataBackupService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IAuditLogService? audit = null, string? databasePath = null)
    {
        _factory = factory;
        _user = user;
        _audit = audit;
        _databasePath = databasePath ?? DatabasePath.Get();
    }

    public async Task CreateBackupAsync(string path, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        await CreateBackupFileAsync(path, cancellationToken);
        if (_audit != null)
            await _audit.LogAsync(_user.UserId, "CreateBackup", "Database", Path.GetFileName(path));
    }

    public async Task RestoreBackupAsync(string path, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        if (!File.Exists(path))
            throw new InvalidOperationException("Fichier de sauvegarde introuvable : " + path);

        await VerifyBackupFileAsync(path, cancellationToken);

        // Sauvegarde automatique de l'etat actuel avant remplacement
        var auto = AutoBackupPath("avant-restauration");
        await CreateBackupFileAsync(auto, cancellationToken);

        SqliteConnection.ClearAllPools();
        TryDeleteSidecars(_databasePath);
        File.Copy(path, _databasePath, overwrite: true);
        SqliteConnection.ClearAllPools();

        if (_audit != null)
            await _audit.LogAsync(_user.UserId, "RestoreBackup", "Database", Path.GetFileName(path));
    }

    public async Task ResetDataAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        // Sauvegarde automatique avant la reinitialisation destructrice
        var auto = AutoBackupPath("avant-reinitialisation");
        await CreateBackupFileAsync(auto, cancellationToken);

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        // Tous les joueurs et leurs donnees (cascade), compositions comprises ;
        // les comptes staff et les parametres de scoring sont conserves
        var players = await db.Players.ToListAsync(cancellationToken);
        db.Players.RemoveRange(players);
        var lineups = await db.Lineups.ToListAsync(cancellationToken);
        db.Lineups.RemoveRange(lineups);
        var playerAccounts = await db.Users
            .Where(u => u.Role == UserRole.Player)
            .ToListAsync(cancellationToken);
        db.Users.RemoveRange(playerAccounts);
        await db.SaveChangesAsync(cancellationToken);

        if (_audit != null)
            await _audit.LogAsync(_user.UserId, "ResetData", "Database", auto);
    }

    private void EnsureAdmin() =>
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);

    private string AutoBackupPath(string prefix)
    {
        var dir = Path.Combine(Path.GetDirectoryName(_databasePath)!, "backups");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}.visionbackup");
    }

    private async Task CreateBackupFileAsync(string path, CancellationToken cancellationToken)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        if (File.Exists(path)) File.Delete(path);

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        var wasOpen = connection.State == System.Data.ConnectionState.Open;
        if (!wasOpen) await connection.OpenAsync(cancellationToken);
        try
        {
            using var command = connection.CreateCommand();
            // VACUUM INTO produit une copie coherente, meme avec le WAL actif
            command.CommandText = "VACUUM INTO '" + Path.GetFullPath(path).Replace("'", "''") + "'";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (!wasOpen) await connection.CloseAsync();
        }
    }

    private static async Task VerifyBackupFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
            await connection.OpenAsync(cancellationToken);

            using var integrity = connection.CreateCommand();
            integrity.CommandText = "PRAGMA integrity_check";
            var result = await integrity.ExecuteScalarAsync(cancellationToken) as string;
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    "Fichier illisible ou corrompu (échec de la vérification d'intégrité). Aucune restauration effectuée.");

            using var tables = connection.CreateCommand();
            tables.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='__EFMigrationsHistory'";
            var historyTables = Convert.ToInt32(
                await tables.ExecuteScalarAsync(cancellationToken));
            if (historyTables == 0)
                throw new InvalidOperationException(
                    "Ce fichier n'est pas une sauvegarde Vision (historique de migrations absent). Aucune restauration effectuée.");
        }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Fichier illisible ou corrompu : " + ex.Message + " Aucune restauration effectuée.");
        }
    }

    private static void TryDeleteSidecars(string databasePath)
    {
        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            try { File.Delete(databasePath + suffix); }
            catch { /* sidecar absent ou en cours d'usage : copie ecrase le fichier principal */ }
        }
    }
}
