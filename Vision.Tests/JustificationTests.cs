using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Domain.Enums;
using Xunit;
using static Vision.Tests.TestData;

namespace Vision.Tests;

public class JustificationTests
{
    private readonly ScoringEngine _engine = new();
    private readonly ScoringConfig _config = DefaultScoringConfig.Create();

    private PlayerScoringInput WingerInput()
    {
        var values = new Dictionary<AttributeKey, int>
        {
            [AttributeKey.Pace] = 88, [AttributeKey.Dribbling] = 85, [AttributeKey.Crossing] = 70, [AttributeKey.Agility] = 65,
            [AttributeKey.Finishing] = 60, [AttributeKey.BallControl] = 55, [AttributeKey.Stamina] = 50,
            [AttributeKey.Vision] = 45, [AttributeKey.Decisions] = 40
        };
        var input = Input(Position.Winger, 19, new EvaluationSnapshot { Date = Now, Values = values });
        input.Matches = new List<MatchSnapshot> { Match(goals: 1, rating: 7) };
        return input;
    }

    [Fact]
    public void Gives_ThreeStrengths_AndTwoWeaknesses()
    {
        var r = _engine.Compute(WingerInput(), _config);
        r.Strengths.Select(s => s.Attribute).Should().BeEquivalentTo(new[] { AttributeKey.Pace, AttributeKey.Dribbling, AttributeKey.Crossing });
        r.Weaknesses.Select(s => s.Attribute).Should().BeEquivalentTo(new[] { AttributeKey.Decisions, AttributeKey.Vision });
        r.Strengths.First().DeltaVsPeers.Should().BeApproximately(28, 0.001); // 88 - repli 60
    }

    [Fact]
    public void LowConfidence_AddsWarning()
    {
        var r = _engine.Compute(WingerInput(), _config);
        r.Justification.Should().Contain(j => j.Kind == JustificationKind.Warning && j.Text.Contains("Confiance faible"));
        r.Justification[0].Text.Should().StartWith("Score global");
    }

    [Fact]
    public void SameInput_AlwaysGivesSameJustification()
    {
        var a = _engine.Compute(WingerInput(), _config).Justification.Select(j => j.Text);
        var b = _engine.Compute(WingerInput(), _config).Justification.Select(j => j.Text);
        a.Should().Equal(b);
    }

    [Fact]
    public void EveryItem_CarriesItsSection_InStableOrder()
    {
        var r = _engine.Compute(WingerInput(), _config);

        r.Justification.Should().AllSatisfy(j => Enum.IsDefined(j.Section));
        var sections = r.Justification.Select(j => j.Section).ToList();
        sections.Should().BeInAscendingOrder();
        sections.Distinct().Should().Equal(
            JustificationSection.Summary,
            JustificationSection.Strengths,
            JustificationSection.Weaknesses,
            JustificationSection.Potential,
            JustificationSection.Style,
            JustificationSection.Warnings,
            JustificationSection.Conclusion);
    }

    [Fact]
    public void Strengths_AndWeaknesses_HaveValueDeltaAndPeer()
    {
        var r = _engine.Compute(WingerInput(), _config);

        var first = r.Justification.First(j => j.Section == JustificationSection.Strengths);
        first.Title.Should().Be("Vitesse");
        first.Value.Should().Be("88");
        first.Delta.Should().Be("+28"); // 88 - repli 60
        first.PeerValue.Should().BeApproximately(60, 0.001);
        first.Detail.Should().Be("par rapport à la référence (60)");

        var weak = r.Justification.Where(j => j.Section == JustificationSection.Weaknesses).ToList();
        weak.Should().HaveCount(2);
        weak.Should().AllSatisfy(j =>
        {
            j.Title.Should().NotBeNullOrWhiteSpace();
            j.Value.Should().NotBeNullOrWhiteSpace();
            j.Delta.Should().NotBeNullOrWhiteSpace();
            j.PeerValue.Should().HaveValue();
        });
    }

    [Fact]
    public void WithPeerAverages_StrengthCarriesRealPeerValue()
    {
        var input = WingerInput();
        input.PeerAverages = Enum.GetValues<AttributeKey>().ToDictionary(k => k, _ => 66.0);

        var r = _engine.Compute(input, _config);
        var first = r.Justification.First(j => j.Section == JustificationSection.Strengths);

        first.Title.Should().Be("Vitesse");
        first.Value.Should().Be("88");
        first.Delta.Should().Be("+22");
        first.PeerValue.Should().BeApproximately(66, 0.001);
        first.Detail.Should().Be("par rapport à la moyenne des ailiers");
    }

    [Fact]
    public void StructuredItems_AreDeterministic()
    {
        var a = _engine.Compute(WingerInput(), _config).Justification;
        var b = _engine.Compute(WingerInput(), _config).Justification;
        a.Should().Equal(b);
    }
}
