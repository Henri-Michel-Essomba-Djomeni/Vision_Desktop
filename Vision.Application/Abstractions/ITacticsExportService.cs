namespace Vision.Application.Abstractions;

// Export PDF d'une composition (terrain dessine, titulaires, remplacants,
// consignes, adversaire et date)
public interface ITacticsExportService
{
    Task ExportPdfAsync(Guid lineupId, string path, CancellationToken cancellationToken = default);
}
