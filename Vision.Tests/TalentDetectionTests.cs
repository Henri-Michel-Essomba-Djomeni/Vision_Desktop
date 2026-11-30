using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

public class TalentDetectionTests
{
    private static readonly ScoringConfig Config = DefaultScoringConfig.Create();

    private static ScoreResult Score(double talent, double potential, RiskLevel risk = RiskLevel.Low) => new()
    {
        TalentScore = talent, Potential = potential, RiskLevel = risk, Confidence = 0.8
    };

    [Fact]
    public void FiltrePositionEtAge()
    {
        var criteria = new TalentSearchCriteria { Position = Position.Winger, MaxAge = 21 };
        TalentDetectionRules.Matches(criteria, 20, Position.Winger, Score(70, 80), Config).Should().BeTrue();
        TalentDetectionRules.Matches(criteria, 22, Position.Winger, Score(70, 80), Config).Should().BeFalse();
        TalentDetectionRules.Matches(criteria, 20, Position.Striker, Score(70, 80), Config).Should().BeFalse();
    }

    [Fact]
    public void FiltreScorePotentielEtRisque()
    {
        var criteria = new TalentSearchCriteria
        {
            MinTalentScore = 65, OnlyHighPotential = true, ExcludeHighInjuryRisk = true
        };
        TalentDetectionRules.Matches(criteria, 19, Position.Striker, Score(70, 82), Config).Should().BeTrue();
        TalentDetectionRules.Matches(criteria, 19, Position.Striker, Score(64, 82), Config).Should().BeFalse();
        TalentDetectionRules.Matches(criteria, 19, Position.Striker, Score(70, 79), Config).Should().BeFalse();
        TalentDetectionRules.Matches(criteria, 19, Position.Striker, Score(70, 82, RiskLevel.High), Config).Should().BeFalse();
    }

    [Fact]
    public void ClassementTrieParScorePuisConfiance()
    {
        static TalentRanking Row(double score, double confidence) => new()
        {
            Player = new Player { FirstName = "A", LastName = "B" },
            Score = new ScoreResult { TalentScore = score, Confidence = confidence }
        };

        var ranked = TalentDetectionRules.Rank(new[] { Row(60, 0.9), Row(80, 0.4), Row(80, 0.7) });
        ranked.Select(r => r.Rank).Should().Equal(1, 2, 3);
        ranked[0].Score.Confidence.Should().Be(0.7);
        ranked[2].Score.TalentScore.Should().Be(60);
    }
}
