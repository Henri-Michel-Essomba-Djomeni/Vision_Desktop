using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Speech;
using Vision.Domain.Enums;
using Xunit;
using static Vision.Tests.TestData;

namespace Vision.Tests;

// Phrases parlees : ordre des sections, aucun symbole, nombres en lettres, determinisme
public sealed class SpokenTextBuilderTests
{
    private readonly ScoringEngine _engine = new();
    private readonly ScoringConfig _config = DefaultScoringConfig.Create();

    private PlayerScoringInput WingerInput(bool withMatch = true)
    {
        var values = new Dictionary<AttributeKey, int>
        {
            [AttributeKey.Pace] = 88, [AttributeKey.Dribbling] = 85, [AttributeKey.Crossing] = 70, [AttributeKey.Agility] = 65,
            [AttributeKey.Finishing] = 60, [AttributeKey.BallControl] = 55, [AttributeKey.Stamina] = 50,
            [AttributeKey.Vision] = 45, [AttributeKey.Decisions] = 40
        };
        var input = Input(Position.Winger, 19, new EvaluationSnapshot { Date = Now, Values = values });
        if (withMatch) input.Matches = new List<MatchSnapshot> { Match(goals: 1, rating: 7) };
        return input;
    }

    [Fact]
    public void Segments_FollowSectionOrder()
    {
        var score = _engine.Compute(WingerInput(), _config);
        var segments = SpokenTextBuilder.Build(score);

        segments.Select(s => s.SectionKey).Should().Equal(
            nameof(JustificationSection.Summary),
            nameof(JustificationSection.Strengths),
            nameof(JustificationSection.Weaknesses),
            nameof(JustificationSection.Potential),
            nameof(JustificationSection.Style),
            nameof(JustificationSection.Warnings),
            nameof(JustificationSection.Conclusion));
    }

    [Fact]
    public void Texts_ContainNoSymbolNorDigit()
    {
        var score = _engine.Compute(WingerInput(), _config);
        var segments = SpokenTextBuilder.Build(score);

        foreach (var segment in segments)
        {
            segment.Text.Should().NotContain("/").And.NotContain("+")
                .And.NotContain("·").And.NotContain("-")
                .And.NotContain("≤").And.NotContain("≥");
            segment.Text.Any(char.IsDigit).Should().BeFalse($"segment {segment.SectionKey} sans chiffres");
        }
    }

    [Fact]
    public void Summary_IsSpokenInWords()
    {
        var score = _engine.Compute(WingerInput(), _config);
        var summary = SpokenTextBuilder.Build(score).First(s => s.SectionKey == nameof(JustificationSection.Summary));

        summary.Text.Should().StartWith("Score global");
        summary.Text.Should().Contain("sur cent");
        summary.Text.Should().Contain("Niveau");
    }

    [Fact]
    public void WithoutMatch_PerformanceIsAbsent()
    {
        var score = _engine.Compute(WingerInput(withMatch: false), _config);
        var summary = SpokenTextBuilder.Build(score).First(s => s.SectionKey == nameof(JustificationSection.Summary));

        summary.Text.Should().Contain("performance non disponible");
    }

    [Fact]
    public void Strengths_MentionValueAndDeltaInWords()
    {
        var score = _engine.Compute(WingerInput(), _config);
        var strengths = SpokenTextBuilder.Build(score).First(s => s.SectionKey == nameof(JustificationSection.Strengths));

        strengths.Text.Should().Contain("Vitesse");
        strengths.Text.Should().Contain("quatre vingt huit");
        strengths.Text.Should().Contain("au dessus");
    }

    [Fact]
    public void SameScore_GivesSameSegments()
    {
        var score = _engine.Compute(WingerInput(), _config);
        SpokenTextBuilder.Build(score).Should().Equal(SpokenTextBuilder.Build(score));
    }
}
