using Vision.Application.Models;
namespace Vision.Application.Abstractions;

// Exports PDF/CSV du cahier des charges (§8.10)
public interface IReportService
{
    Task ExportPlayerPdfAsync(Guid playerId, string path, byte[]? radarPng, string author);
    Task ExportPlayersCsvAsync(IEnumerable<PlayerListItem> players, string path);
}
