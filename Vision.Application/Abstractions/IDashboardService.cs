using Vision.Application.Models;
namespace Vision.Application.Abstractions;

public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync();
}
