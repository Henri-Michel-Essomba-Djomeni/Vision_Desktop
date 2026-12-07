using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Benchmark anonyme des joueurs comparables (agregats uniquement) et
// version staff nominative reservee aux roles autorises dans leur portee.
public interface IBenchmarkService
{
    Task<BenchmarkResult> GetAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<BenchmarkStaffView> GetStaffAsync(Guid playerId, CancellationToken cancellationToken = default);
}
