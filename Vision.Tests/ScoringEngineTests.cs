using FluentAssertions;
using Vision.Application.Scoring;
using Vision.Domain.Enums;
using Vision.Application.Models;
using Xunit;
using static Vision.Tests.TestData;

namespace Vision.Tests;

public class ScoringEngineTests
{
    private readonly ScoringEngine _engine = new();
    private readonly ScoringConfig _config = DefaultScoringConfig.Create();

    [Fact]
    public void CurrentAbility_Striker_MatchesManualCalculation()
    {
        var values = new Dictionary<AttributeKey, int>
        {
            [AttributeKey.Finishing] = 80, [AttributeKey.Pace] = 70, [AttributeKey.Composure] = 60,
            [AttributeKey.BallControl] = 50, [AttributeKey.Dribbling] = 40, [AttributeKey.Decisions] = 30,
            [AttributeKey.Strength] = 20, [AttributeKey.Jumping] = 10, [AttributeKey.WorkRate] = 90, [AttributeKey.Agility] = 100
        };
        var eval = new EvaluationSnapshot { Date = Now, Values = values };
        // Poids 5,3,3,2,2,2,2,1,1,1 (somme 22) -> 1270 / 22
        CurrentAbilityCalculator.Compute(new[] { eval }, Position.Striker, _config)
            .Should().BeApproximately(1270.0 / 22.0, 0.001);
    }

    [Fact]
    public void CurrentAbility_DoublingAllWeights_DoesNotChangeResult()
    {
        var doubled = _config.Clone();
        foreach (var weights in doubled.Weights.Values)
            foreach (var key in weights.Keys.ToList()) weights[key] *= 2;
        var evals = new[] { Flat(Now, 70) };
        var values = new Dictionary<AttributeKey, int> { [AttributeKey.Finishing] = 90, [AttributeKey.Pace] = 40 };
        evals[0].Values = values;
        CurrentAbilityCalculator.Compute(evals, Position.Striker, doubled)
            .Should().BeApproximately(CurrentAbilityCalculator.Compute(evals, Position.Striker, _config), 1e-9);
    }

    [Fact]
    public void CurrentAbility_UsesRecencyCoefficients()
    {
        // Fournies dans le desordre : 0,5 x 80 + 0,3 x 70 + 0,2 x 60 = 73
        var evals = new[] { Flat(Now, 80), Flat(Now.AddMonths(-8), 60), Flat(Now.AddMonths(-4), 70) };
        CurrentAbilityCalculator.Compute(evals, Position.Striker, _config).Should().BeApproximately(73, 0.001);
    }

    [Fact]
    public void CurrentAbility_SingleEvaluation_IsRenormalized()
    {
        CurrentAbilityCalculator.Compute(new[] { Flat(Now, 64) }, Position.Winger, _config).Should().BeApproximately(64, 0.001);
    }

    [Fact]
    public void CurrentAbility_OnlyThreeMostRecentEvaluationsCount()
    {
        var evals = new[] { Flat(Now.AddMonths(-12), 10), Flat(Now.AddMonths(-8), 60), Flat(Now.AddMonths(-4), 70), Flat(Now, 80) };
        CurrentAbilityCalculator.Compute(evals, Position.Striker, _config).Should().BeApproximately(73, 0.001);
    }

    [Fact]
    public void NoMatch_PerformanceIsNull_AndScoreUsesCurrentAndPotentialOnly()
    {
        var r = _engine.Compute(Input(Position.Striker, 20, Flat(Now, 70)), _config);
        r.Performance.Should().BeNull();
        r.TalentScore.Should().BeApproximately(0.6 * r.CurrentAbility + 0.4 * r.Potential, 1e-9);
    }

    [Fact]
    public void Matches_UnderTwentyMinutes_AreIgnored()
    {
        PerformanceCalculator.Compute(new[] { Match(minutes: 19) }, Position.Striker).Should().BeNull();
        PerformanceCalculator.Compute(new[] { Match(minutes: 19), Match(minutes: 90) }, Position.Striker).Should().NotBeNull();
    }

    [Fact]
    public void Goalkeeper_UsesRatingAndSaveScore()
    {
        // note 7 -> 70 ; arrets 8 / (8+2) = 0,8 -> (0,8-0,5)/0,4 x 100 = 75 ; PI = 72,5
        var pi = PerformanceCalculator.Compute(new[] { Match(rating: 7, saves: 8, conceded: 2) }, Position.Goalkeeper);
        pi!.Value.Should().BeApproximately(72.5, 0.001);
    }

    [Fact]
    public void PassAccuracy_IsIgnoredUnderTwentyAttempts()
    {
        // Attaquant : poids (0,35 ; 0,50 ; 0,05 ; 0,10). Sans passes : (0,35 x 60) / 0,90
        var ignored = PerformanceCalculator.Compute(new[] { Match(rating: 6, passesAttempted: 10, passesCompleted: 10) }, Position.Striker);
        ignored!.Value.Should().BeApproximately(0.35 * 60 / 0.90, 0.001);
        var counted = PerformanceCalculator.Compute(new[] { Match(rating: 6, passesAttempted: 20, passesCompleted: 20) }, Position.Striker);
        counted!.Value.Should().BeApproximately(0.35 * 60 + 0.10 * 100, 0.001);
    }

    [Fact]
    public void Confidence_NoData_IsZero()
    {
        _engine.Compute(Input(Position.Striker, 25), _config).Confidence.Should().Be(0);
    }

    [Fact]
    public void Confidence_FullData_IsOne()
    {
        var input = Input(Position.Striker, 25, Flat(Now.AddMonths(-8), 60), Flat(Now.AddMonths(-4), 65), Flat(Now, 70));
        input.Matches = Enumerable.Range(1, 10).Select(i => Match(daysAgo: i * 7, minutes: 90)).ToList();
        _engine.Compute(input, _config).Confidence.Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void SameInput_GivesSameOutput()
    {
        var input = Input(Position.Winger, 19, Flat(Now.AddMonths(-4), 60), Flat(Now, 70));
        input.Matches = new List<MatchSnapshot> { Match(goals: 1, rating: 7.2) };
        var a = _engine.Compute(input, _config);
        var b = _engine.Compute(input, _config);
        a.TalentScore.Should().Be(b.TalentScore);
        a.Justification.Should().Equal(b.Justification);
    }
}
