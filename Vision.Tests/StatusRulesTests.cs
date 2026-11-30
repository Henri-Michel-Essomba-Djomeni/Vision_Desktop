using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

public class StatusRulesTests
{
    private static readonly DateTime Today = new(2026, 11, 30);

    [Fact]
    public void StatutContratSelonLEcheance()
    {
        StatusRules.ContractStatusOf(Today.AddDays(-1), Today).Should().Be(ContractStatus.Expired);
        StatusRules.ContractStatusOf(Today.AddDays(90), Today).Should().Be(ContractStatus.ExpiringSoon);
        StatusRules.ContractStatusOf(Today.AddDays(181), Today).Should().Be(ContractStatus.Active);
    }

    [Fact]
    public void BlessureActiveSansRetourOuRetourFutur()
    {
        StatusRules.IsInjuryActive(new Injury(), Today).Should().BeTrue();
        StatusRules.IsInjuryActive(new Injury { ActualReturn = Today.AddDays(5) }, Today).Should().BeTrue();
        StatusRules.IsInjuryActive(new Injury { ActualReturn = Today.AddDays(-1) }, Today).Should().BeFalse();
    }

    [Fact]
    public void LibelleGravite()
    {
        StatusRules.SeverityText(InjurySeverity.Minor).Should().Be("Légère");
        StatusRules.SeverityText(InjurySeverity.Moderate).Should().Be("Modérée");
        StatusRules.SeverityText(InjurySeverity.Severe).Should().Be("Grave");
    }
}
