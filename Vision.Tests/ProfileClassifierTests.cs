using FluentAssertions;
using Vision.Application.Scoring;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

public class ProfileClassifierTests
{
    private readonly ScoringConfig _c = DefaultScoringConfig.Create();

    private PlayerProfile P(int age, double pot, double talent) => ProfileClassifier.Classify(age, pot, talent, _c).Profile;

    [Fact] public void Gem_At21_Pot80_Score65() => P(21, 80, 65).Should().Be(PlayerProfile.Gem);
    [Fact] public void Age22_IsNeverGem() => P(22, 85, 79).Should().Be(PlayerProfile.ReliableStarter);
    [Fact] public void Age22_Score80_IsConfirmedElite() => P(22, 85, 80).Should().Be(PlayerProfile.ConfirmedElite);
    [Fact] public void Potential79_99_IsNotGem() => P(21, 79.99, 70).Should().Be(PlayerProfile.RisingProspect);
    [Fact] public void Gem_NeedsScore65() => P(21, 80, 64.99).Should().Be(PlayerProfile.RisingProspect);
    [Fact] public void Age21_IsNotElite() => P(21, 70, 85).Should().Be(PlayerProfile.ReliableStarter);
    [Fact] public void RulePriority_GemBeforeElite() { P(21, 90, 85).Should().Be(PlayerProfile.Gem); P(22, 90, 85).Should().Be(PlayerProfile.ConfirmedElite); }
    [Fact] public void Rotation_At50_LimitedBelow() { P(25, 60, 50).Should().Be(PlayerProfile.RotationPlayer); P(25, 60, 49.99).Should().Be(PlayerProfile.LimitedProfile); }

    [Fact]
    public void Gem_WithLowConfidence_MeansCompleteData() =>
        ProfileClassifier.Recommend(PlayerProfile.Gem, 0.3, RiskLevel.Low, _c).Value.Should().Be(Recommendation.CompleteData);

    [Fact]
    public void ConfirmedElite_WithHighRisk_MeansFollowClosely() =>
        ProfileClassifier.Recommend(PlayerProfile.ConfirmedElite, 0.9, RiskLevel.High, _c).Value.Should().Be(Recommendation.FollowClosely);

    [Fact]
    public void Gem_WithGoodConfidenceAndLowRisk_MeansRecruit() =>
        ProfileClassifier.Recommend(PlayerProfile.Gem, 0.8, RiskLevel.Low, _c).Value.Should().Be(Recommendation.Recruit);

    [Fact]
    public void RotationObserve_LimitedDiscard()
    {
        ProfileClassifier.Recommend(PlayerProfile.RotationPlayer, 1, RiskLevel.Low, _c).Value.Should().Be(Recommendation.Observe);
        ProfileClassifier.Recommend(PlayerProfile.LimitedProfile, 1, RiskLevel.Low, _c).Value.Should().Be(Recommendation.Discard);
    }

    [Fact]
    public void Archetype_KeepsHighestAverageStyle()
    {
        var finisher = new Dictionary<AttributeKey, double>
        {
            [AttributeKey.Finishing] = 90, [AttributeKey.Composure] = 90, [AttributeKey.Decisions] = 90,
            [AttributeKey.Strength] = 30, [AttributeKey.Jumping] = 30, [AttributeKey.BallControl] = 30,
            [AttributeKey.Pace] = 30, [AttributeKey.Dribbling] = 30, [AttributeKey.Agility] = 30
        };
        ProfileClassifier.Archetype(Position.Striker, finisher).Should().Be("Renard des surfaces");

        var target = new Dictionary<AttributeKey, double>(finisher)
        {
            [AttributeKey.Finishing] = 30, [AttributeKey.Composure] = 30, [AttributeKey.Decisions] = 30,
            [AttributeKey.Strength] = 90, [AttributeKey.Jumping] = 90, [AttributeKey.BallControl] = 90
        };
        ProfileClassifier.Archetype(Position.Striker, target).Should().Be("Pivot puissant");
    }
}
