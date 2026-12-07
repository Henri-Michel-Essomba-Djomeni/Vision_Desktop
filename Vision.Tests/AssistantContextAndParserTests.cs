using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Video;
using Xunit;

namespace Vision.Tests;

// Contexte assistant : aucune identite, medical filtre selon les droits du role
public sealed class AssistantContextBuilderTests
{
    private static AssistantPlayerData Sample() => new(
        PositionLabel: "Ailier",
        AgeYears: 19,
        CurrentAbility: 74,
        Potential: 86,
        Performance: 71,
        Strengths: ["Vitesse"],
        Weaknesses: ["Prise de décision"],
        Minutes7Days: 90,
        Minutes28Days: 270,
        InjuryStatus: "Entorse (cheville)",
        InjuryRisk: 80);

    [Fact]
    public void WithoutMedical_InjuryDataIsAbsent()
    {
        var text = AssistantContextBuilder.BuildPlayer(Sample(), includeMedical: false);

        text.Should().Contain("Ailier").And.Contain("19 ans");
        text.Should().Contain("Vitesse");
        text.Should().NotContain("Entorse");
        text.Should().NotContain("Risque de blessure");
    }

    [Fact]
    public void WithMedical_InjuryDataIsPresent()
    {
        var text = AssistantContextBuilder.BuildPlayer(Sample(), includeMedical: true);

        text.Should().Contain("Entorse (cheville)");
        text.Should().Contain("Risque de blessure : 80 sur 100");
    }

    [Fact]
    public void Context_NeverContainsIdentityOrAmounts()
    {
        var text = AssistantContextBuilder.BuildPlayer(Sample(), includeMedical: true);
        text.Should().NotContain("€").And.NotContain("salaire").And.NotContain("Contrat");
    }

    [Fact]
    public void Squad_ContainsOnlyAggregates()
    {
        var text = AssistantContextBuilder.BuildSquad([Sample(), Sample()], activeInjuries: 3);

        text.Should().Contain("2 joueurs");
        text.Should().Contain("Blessures actives : 3");
        text.Should().NotContain("Entorse");
    }
}
