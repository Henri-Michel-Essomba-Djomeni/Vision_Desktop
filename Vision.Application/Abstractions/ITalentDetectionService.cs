using Vision.Application.Models;
namespace Vision.Application.Abstractions;

public interface ITalentDetectionService
{
    Task<IReadOnlyList<TalentRanking>> SearchAsync(TalentSearchCriteria criteria);
}
