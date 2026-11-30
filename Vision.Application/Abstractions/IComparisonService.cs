using Vision.Application.Models;
namespace Vision.Application.Abstractions;

public interface IComparisonService
{
    Task<ComparisonResult> CompareAsync(IReadOnlyList<Guid> playerIds);
}
