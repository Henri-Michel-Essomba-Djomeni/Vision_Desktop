using System.Reflection;
using FluentAssertions;
using Vision.Application.Benchmark;
using Vision.Application.Models;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

// Cohorte, percentiles, elargissements, anonymat structurel
public sealed class BenchmarkPureTests
{
    private static BenchmarkPlayerInput Player(Guid id, Position position, int age, int height,
        double talent = 70, bool archived = false) => new(
            id, position, age, height, archived,
            CurrentAbility: talent, Potential: talent, Performance: talent,
            TalentScore: talent, Progress3Months: 0,
            Radar: new Dictionary<AttributeKey, double>(),
            GoalsPer90: 0.3, AssistsPer90: 0.2, PassAccuracy: 80);

    private readonly PeerBenchmarkService _service = new();

    [Fact]
    public void Cohort_MatchesPositionAgeAndHeight_ExcludingSelfAndArchived()
    {
        var target = Player(Guid.NewGuid(), Position.Winger, 19, 175, talent: 80);
        var population = new[]
        {
            target, // lui-meme : toujours exclu
            Player(Guid.NewGuid(), Position.Winger, 19, 174, 60),
            Player(Guid.NewGuid(), Position.Winger, 20, 178, 62),
            Player(Guid.NewGuid(), Position.Winger, 18, 171, 64),
            Player(Guid.NewGuid(), Position.Winger, 19, 176, 66),
            Player(Guid.NewGuid(), Position.Winger, 20, 179, 68),
            Player(Guid.NewGuid(), Position.Winger, 19, 175, 99, archived: true),
            Player(Guid.NewGuid(), Position.Striker, 19, 175, 90),
            Player(Guid.NewGuid(), Position.Winger, 25, 175, 90),
            Player(Guid.NewGuid(), Position.Winger, 19, 195, 90)
        };

        var result = _service.Compute(target, population);

        result.IsSufficient.Should().BeTrue();
        result.SampleSize.Should().Be(5);
        result.WidenedSteps.Should().BeEmpty();
        result.CriteriaUsed.Should().Contain("Taille ± 5 cm");
    }

    [Fact]
    public void Percentile_KnownValues()
    {
        var target = Player(Guid.NewGuid(), Position.Winger, 19, 175, talent: 70);
        var population = new[] { 50.0, 60, 70, 80, 90 }
            .Select(v => Player(Guid.NewGuid(), Position.Winger, 19, 175, v)).ToList();

        var result = _service.Compute(target, population);
        var talent = result.Indicators.First(i => i.Key == "talent");

        talent.Percentile.Should().BeApproximately(50, 0.001);
        talent.CohortMean.Should().BeApproximately(70, 0.001);
        talent.CohortMedian.Should().BeApproximately(70, 0.001);
        talent.BandLabel.Should().Be("dans la moyenne");
    }

    [Fact]
    public void Bands_AreDocumentedThresholds()
    {
        PeerBenchmarkService.BandFor(95).Should().Be("nettement au-dessus");
        PeerBenchmarkService.BandFor(65).Should().Be("au-dessus");
        PeerBenchmarkService.BandFor(50).Should().Be("dans la moyenne");
        PeerBenchmarkService.BandFor(20).Should().Be("en dessous");
        PeerBenchmarkService.BandFor(5).Should().Be("nettement en dessous");
    }

    [Fact]
    public void Widening_ProgressivelyRelaxesCriteria_AndListsSteps()
    {
        var target = Player(Guid.NewGuid(), Position.Winger, 19, 175, talent: 80);
        var population = new List<BenchmarkPlayerInput>
        {
            Player(Guid.NewGuid(), Position.Winger, 19, 195, 60), // taille hors critere
            Player(Guid.NewGuid(), Position.Winger, 20, 160, 61),
            Player(Guid.NewGuid(), Position.Winger, 21, 190, 62), // age +2
            Player(Guid.NewGuid(), Position.Winger, 22, 175, 63), // age +3
            Player(Guid.NewGuid(), Position.Winger, 16, 175, 64), // age -3
            Player(Guid.NewGuid(), Position.Winger, 22, 175, 65)
        };

        var result = _service.Compute(target, population);

        result.IsSufficient.Should().BeTrue();
        result.SampleSize.Should().Be(6);
        result.WidenedSteps.Should().Equal(
            "Taille retirée", "Âge élargi à ± 2 ans", "Âge élargi à ± 3 ans");
        result.CriteriaUsed.Should().Contain("Âge ± 3 ans");
    }

    [Fact]
    public void Refuses_BelowFiveEvenWhenWidenedToPositionOnly()
    {
        var target = Player(Guid.NewGuid(), Position.Goalkeeper, 30, 190);
        var population = new[]
        {
            Player(Guid.NewGuid(), Position.Goalkeeper, 30, 190),
            Player(Guid.NewGuid(), Position.Goalkeeper, 28, 188),
            Player(Guid.NewGuid(), Position.Goalkeeper, 33, 185),
            Player(Guid.NewGuid(), Position.Winger, 30, 190)
        };

        var result = _service.Compute(target, population);

        result.IsSufficient.Should().BeFalse();
        result.SampleSize.Should().Be(3);
        result.Indicators.Should().BeEmpty();
    }

    [Fact]
    public void Result_HasNoIdentifyingPropertyByReflection()
    {
        AssertNoIdentifyingProperties(typeof(BenchmarkResult));
        AssertNoIdentifyingProperties(typeof(BenchmarkIndicator));
    }

    private static void AssertNoIdentifyingProperties(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            property.PropertyType.Should().NotBe(typeof(Guid),
                $"{type.Name}.{property.Name} ne doit pas exposer d'identifiant");
            property.PropertyType.Should().NotBe(typeof(Guid?));
            property.Name.Should().NotContain("FullName").And.NotContain("Name_")
                .And.NotContain("Club").And.NotContain("Birth");
            if (property.PropertyType == typeof(string))
            {
                property.Name.Should().BeOneOf("Key", "Label", "BandLabel");
            }
            if (property.PropertyType.IsGenericType)
            {
                foreach (var arg in property.PropertyType.GetGenericArguments())
                    AssertNoIdentifyingProperties(arg);
            }
        }
    }

    [Fact]
    public void TextBuilder_ProducesCleanFrenchSentencesWithoutSymbols()
    {
        var target = Player(Guid.NewGuid(), Position.Winger, 19, 175, talent: 85);
        var population = Enumerable.Range(0, 8)
            .Select(i => Player(Guid.NewGuid(), Position.Winger, 19, 175, 60 + i)).ToList();
        var result = _service.Compute(target, population, minCohort: 5);

        var sentences = BenchmarkTextBuilder.Build(result, "ailiers", 18, 20);

        sentences.Should().NotBeEmpty().And.HaveCountLessThanOrEqualTo(5);
        sentences[0].Should().Contain("échantillon");
        foreach (var sentence in sentences)
        {
            sentence.Should().NotContain("/").And.NotContain("+")
                .And.NotContain("·").And.NotContain("-").And.NotContain("%");
        }
    }
}
