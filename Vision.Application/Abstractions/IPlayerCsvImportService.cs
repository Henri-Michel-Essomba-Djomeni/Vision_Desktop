using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Import CSV de joueurs : apercu valide/invalide/doublon puis import des
// lignes valides (permission EditPlayer, audit)
public interface IPlayerCsvImportService
{
    string BuildTemplateCsv();
    Task<PlayerImportPreview> PreviewAsync(string path, CancellationToken cancellationToken = default);
    Task<PlayerImportSummary> ImportAsync(string path, CancellationToken cancellationToken = default);
}
