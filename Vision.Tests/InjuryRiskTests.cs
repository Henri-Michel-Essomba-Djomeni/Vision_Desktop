using FluentAssertions;
using Vision.Application.Scoring;
using Vision.Domain.Enums;
using Xunit;
using static Vision.Tests.TestData;

namespace Vision.Tests;

public class InjuryRiskTests
{
    private readonly ScoringConfig _config = DefaultScoringConfig.Create();

    private double Risk(int age, params Vision.Application.Models.InjurySnapshot[] injuries) =>
        InjuryRiskCalculator.Compute(injuries, age, Now, _config).Risk;

    [Fact]
    public void NoInjury_RiskIsZero() => Risk(25).Should().Be(0);

    [Fact]
    public void OneInjury_CountsInjuryAndDaysLost() =>
        Risk(25, Injury("Cheville", 30, 20)).Should().BeApproximately(10 + 0.3 * 20, 1e-9);

    [Fact]
    public void RepeatedInjuryOnSameZone_IncreasesRisk()
    {
        var same = Risk(25, Injury("Cuisse", 100, 10), Injury("Cuisse", 200, 10));
        var different = Risk(25, Injury("Cuisse", 100, 10), Injury("Genou", 200, 10));
        same.Should().BeApproximately(different + 12, 1e-9);
    }

    [Fact]
    public void AgeRisk_IsAdded()
    {
        Risk(33).Should().Be(15);
        Risk(30).Should().Be(8);
        Risk(28).Should().Be(0);
    }

    [Fact]
    public void Thresholds_AreTwentyFiveAndFiftyFive()
    {
        InjuryRiskCalculator.LevelFor(24.9, _config).Should().Be(RiskLevel.Low);
        InjuryRiskCalculator.LevelFor(25, _config).Should().Be(RiskLevel.Moderate);
        InjuryRiskCalculator.LevelFor(54.9, _config).Should().Be(RiskLevel.Moderate);
        InjuryRiskCalculator.LevelFor(55, _config).Should().Be(RiskLevel.High);
    }

    [Fact]
    public void OldInjuries_AreIgnoredBeyondTwelveMonths() =>
        Risk(25, Injury("Genou", 400, 60)).Should().Be(0);
}
