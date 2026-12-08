namespace Vision.Application.Abstractions;

// Sauvegarde, restauration et reinitialisation de la base (Admin uniquement,
// audite). Les secrets DPAPI vivent hors de la base : ils ne sont jamais
// inclus dans une sauvegarde.
public interface IDataBackupService
{
    Task CreateBackupAsync(string path, CancellationToken cancellationToken = default);
    Task RestoreBackupAsync(string path, CancellationToken cancellationToken = default);
    Task ResetDataAsync(CancellationToken cancellationToken = default);
}
