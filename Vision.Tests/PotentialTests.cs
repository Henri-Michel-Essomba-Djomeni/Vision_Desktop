using FluentAssertions;
using Vision.Application.Scoring;
using Vision.Domain.Enums;
using Xunit;
using static Vision.Tests.TestData;

namespace Vision.Tests;

public class PotentialTests
{
    private readonly ScoringConfig _config = DefaultScoringConfig.Create();

    [Fact]
    public void Age18_PositiveTrend_GivesHigherPotentialThanFlatTrend()
    {
        PotentialCalculator.Compute(70, 18, 1).Should().BeApproximately(84, 1e-9);
        PotentialCalculator.Compute(70, 18, 0).Should().BeApproximately(77, 1e-9);
    }

    [Fact]
    public void Age27_PotentialEqualsCurrentAbility()
    {
        PotentialCalculator.Compute(70, 27, 1).Should().Be(70);
    }

    [Fact]
    public void Potential_NeverExceedsHundred()
    {
        PotentialCalculator.Compute(95, 16, 1).Should().Be(100);
    }

    [Fact]
    public void SingleEvaluation_TrendIsNeutral()
    {
        PotentialCalculator.Trend(new[] { (Now, 60.0) }).Factor.Should().Be(0.5);
    }

    [Fact]
    public void Trend_FlatSeries_IsZero_AndStrongProgressionIsOne()
    {
        PotentialCalculator.Trend(new[] { (Now.AddMonths(-4), 70.0), (Now, 70.0) }).Factor.Should().Be(0);
        PotentialCalculator.Trend(new[] { (Now.AddMonths(-4), 60.0), (Now, 70.0) }).Factor.Should().Be(1);
    }

    [Fact]
    public void Trend_UsesRegressionInPointsPerSixMonths()
    {
        // 1 point en 120 jours -> 1 / (120 / 30,4375) x 6 = 1,521875 -> facteur 0,5073
        var t = PotentialCalculator.Trend(new[] { (Now.AddDays(-120), 60.0), (Now, 61.0) });
        t.SlopePer6Months!.Value.Should().BeApproximately(1.521875, 0.0001);
        t.Factor.Should().BeApproximately(0.5073, 0.001);
    }

    [Fact]
    public void Engine_ProgressingYoungPlayerHasHigherPotentialThanStagnatingOne()
    {
        var engine = new ScoringEngine();
        var up = engine.Compute(Input(Position.Winger, 18, Flat(Now.AddMonths(-8), 60), Flat(Now.AddMonths(-4), 66), Flat(Now, 72)), _config);
        var flat = engine.Compute(Input(Position.Winger, 18, Flat(Now.AddMonths(-8), 72), Flat(Now.AddMonths(-4), 72), Flat(Now, 72)), _config);
        up.Potential.Should().BeGreaterThan(flat.Potential);
    }
}
