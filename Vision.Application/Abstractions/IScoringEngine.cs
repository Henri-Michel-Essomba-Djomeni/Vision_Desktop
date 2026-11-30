using Vision.Application.Models;
using Vision.Application.Scoring;
namespace Vision.Application.Abstractions;

public interface IScoringEngine
{
    ScoreResult Compute(PlayerScoringInput input, ScoringConfig config);
}
