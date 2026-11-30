using FluentAssertions;
using Vision.Application.Scoring;
using Xunit;

namespace Vision.Tests;

public class ComparisonTests
{
    [Fact]
    public void Per90SansMinutesRenvoieZero() => ComparisonRules.Per90(3, 0).Should().Be(0);

    [Fact]
    public void Per90CalculeLesButsPar90() => ComparisonRules.Per90(2, 180).Should().Be(1);

    [Fact]
    public void AttributsGagnesParJoueurAvecEgalite()
    {
        var won = ComparisonRules.AttributesWon(new[]
        {
            new[] { 70.0, 50.0, 60.0 },
            new[] { 70.0, 60.0, 40.0 },
            new[] { 60.0, 80.0, 60.0 }
        });
        won.Should().Equal(2, 1, 2);
    }

    [Fact]
    public void PlusGrandsEcartsTriesParDeltaDecroissant()
    {
        var axes = new[] { "Finition", "Passes", "Vitesse", "Défense" };
        var series = new[]
        {
            new[] { 70.0, 60.0, 50.0, 40.0 },
            new[] { 60.0, 70.0, 80.0, 40.0 },
            new[] { 50.0, 55.0, 45.0, 90.0 }
        };
        var edges = ComparisonRules.BiggestEdges(axes, series, new[] { "A", "B", "C" });

        edges.Should().HaveCount(3);
        edges[0].Axis.Should().Be("Défense");
        edges[0].PlayerName.Should().Be("C");
        edges[0].Delta.Should().Be(50);
        edges[1].Axis.Should().Be("Vitesse");
        edges[2].Axis.Should().Be("Finition");
    }
}
