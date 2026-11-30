using Vision.Application.Scoring;
namespace Vision.Application.Abstractions;

public interface ISettingsService
{
    Task<ScoringConfig> GetConfigAsync();
    Task SaveConfigAsync(ScoringConfig config);
    Task ResetToDefaultAsync();
}
