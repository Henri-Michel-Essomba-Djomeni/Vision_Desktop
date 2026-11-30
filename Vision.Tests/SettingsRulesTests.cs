using FluentAssertions;
using Vision.Application.Scoring;
using Xunit;

namespace Vision.Tests;

public class SettingsRulesTests
{
    [Fact]
    public void SommeDesCoefficientsDoitFaireUn()
    {
        SettingsRules.TalentWeightsAreValid(0.45, 0.30, 0.25).Should().BeTrue();
        SettingsRules.TalentWeightsAreValid(0.45, 0.30, 0.26).Should().BeFalse();
        SettingsRules.TalentWeightSum(0.45, 0.30, 0.25).Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void ConfigurationParDefautEstValide()
    {
        SettingsRules.Validate(DefaultScoringConfig.Create()).Should().BeEmpty();
    }

    [Fact]
    public void ConfigurationInvalideSignaleLesErreurs()
    {
        var config = DefaultScoringConfig.Create();
        config.WeightPotential = 0.4; // somme 1.10
        config.InjuryHighThreshold = 10; // inferieur au seuil modere

        var errors = SettingsRules.Validate(config);
        errors.Should().Contain("somme des coefficients");
        errors.Should().Contain("seuil de risque élevé");
    }
}
