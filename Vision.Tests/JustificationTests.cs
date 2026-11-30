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
}
