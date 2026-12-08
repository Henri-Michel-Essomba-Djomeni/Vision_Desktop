using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

// Explain doit donner exactement les memes resultats que Compute, avec des
// sommes de termes qui retombent sur chaque resultat intermediaire
public sealed class ScoreExplainTests
{
    private static readonly ScoringConfig Config = DefaultScoringConfig.Create();
    private static readonly ScoringEngine Engine = new();
    private static readonly DateTime AsOf = new(2026, 12, 8);

    private static EvaluationSnapshot Eval(DateTime date, int baseValue) => new()
    {
        Date = date,
        Values = Enum.GetValues<AttributeKey>().ToDictionary(a => a, _ => baseValue)
    };

    private static MatchSnapshot Match(DateTime date, int goals = 0, int assists = 0,
        int saves = 0, int conceded = 0, double rating = 7.0) => new()
    {
        Date = date, MinutesPlayed = 90, Goals = goals, Assists = assists,
        KeyPasses = 2, PassesAttempted = 40, PassesCompleted = 32,
        TacklesWon = 2, Interceptions = 2, Saves = saves, GoalsConceded = conceded,
        Rating = rating
    };

    private static PlayerScoringInput Striker() => new()
    {
        AsOf = AsOf, Age = 24, Position = Position.Striker,
        Evaluations =
        [
            Eval(AsOf.AddMonths(-8), 74), Eval(AsOf.AddMonths(-4), 78), Eval(AsOf.AddMonths(-1), 82)
        ],
        Matches = Enumerable.Range(0, 10)
            .Select(i => Match(AsOf.AddDays(-7 * i - 3), goals: i % 3 == 0 ? 1 : 0, assists: 1))
            .ToList(),
        Injuries = []
    };

    private static PlayerScoringInput Goalkeeper() => new()
    {
        AsOf = AsOf, Age = 27, Position = Position.Goalkeeper,
        Evaluations = [Eval(AsOf.AddMonths(-6), 80), Eval(AsOf.AddMonths(-2), 83)],
        Matches = Enumerable.Range(0, 8)
            .Select(i => Match(AsOf.AddDays(-7 * i - 2), saves: 5, conceded: 1, rating: 7.5))
            .ToList(),
        Injuries =
        [
            new InjurySnapshot
            {
                BodyPart = "Genou", StartDate = AsOf.AddMonths(-3), DaysLost = 20,
                Severity = InjurySeverity.Moderate
            }
        ]
    };

    private static PlayerScoringInput YoungProgressing() => new()
    {
        AsOf = AsOf, Age = 17, Position = Position.Winger,
        Evaluations =
        [
            Eval(AsOf.AddMonths(-12), 55), Eval(AsOf.AddMonths(-8), 62),
            Eval(AsOf.AddMonths(-4), 70), Eval(AsOf.AddMonths(-1), 76)
        ],
        Matches = Enumerable.Range(0, 6)
            .Select(i => Match(AsOf.AddDays(-14 * i - 5), goals: 1, assists: 2, rating: 7.8))
            .ToList(),
        Injuries = []
    };

    private static PlayerScoringInput NoMatches() => new()
    {
        AsOf = AsOf, Age = 21, Position = Position.CentralMid,
        Evaluations = [Eval(AsOf.AddMonths(-3), 72), Eval(AsOf.AddMonths(-1), 75)],
        Matches = [],
        Injuries = []
    };

    private static PlayerScoringInput NoEvaluations() => new()
    {
        AsOf = AsOf, Age = 30, Position = Position.CentreBack,
        Evaluations = [],
        Matches = [Match(AsOf.AddDays(-7), rating: 6.5), Match(AsOf.AddDays(-14), rating: 7)],
        Injuries =
        [
            new InjurySnapshot
            {
                BodyPart = "Cuisse", StartDate = AsOf.AddMonths(-2), DaysLost = 30,
                Severity = InjurySeverity.Moderate
            },
            new InjurySnapshot
            {
                BodyPart = "Cuisse", StartDate = AsOf.AddMonths(-14), DaysLost = 10,
                Severity = InjurySeverity.Minor
            }
        ]
    };

    public static IEnumerable<object[]> FivePlayers =>
    [
        [Striker()],
        [Goalkeeper()],
        [YoungProgressing()],
        [NoMatches()],
        [NoEvaluations()]
    ];

    [Theory]
    [MemberData(nameof(FivePlayers))]
    public void Explain_EqualsCompute_Exactly(PlayerScoringInput input)
    {
        var expected = Engine.Compute(input, Config);
        var breakdown = ScoringEngine.Explain(input, Config);

        breakdown.Result.CurrentAbility.Should().Be(expected.CurrentAbility);
        breakdown.Result.Potential.Should().Be(expected.Potential);
        breakdown.Result.Performance.Should().Be(expected.Performance);
        breakdown.Result.TalentScore.Should().Be(expected.TalentScore);
        breakdown.Result.Confidence.Should().Be(expected.Confidence);
        breakdown.Result.InjuryRisk.Should().Be(expected.InjuryRisk);
        breakdown.Result.RiskLevel.Should().Be(expected.RiskLevel);
        breakdown.Result.Profile.Should().Be(expected.Profile);
        breakdown.Result.Recommendation.Should().Be(expected.Recommendation);

        // Les fins de chaine du detail retombent sur les resultats
        breakdown.CurrentAbility.FinalScore.Should().Be(expected.CurrentAbility);
        breakdown.Potential.Result.Should().Be(expected.Potential);
        breakdown.Talent.Result.Should().Be(expected.TalentScore);
        breakdown.Confidence.Result.Should().Be(expected.Confidence);
        breakdown.InjuryRisk.Result.Should().Be(expected.InjuryRisk);
        if (expected.Performance.HasValue)
            breakdown.Performance!.Result.Should().Be(expected.Performance.Value);
        else
            breakdown.Performance.Should().BeNull();
        breakdown.Profile.Profile.Should().Be(expected.Profile);
        breakdown.Recommendation.Value.Should().Be(expected.Recommendation);
    }

    [Theory]
    [MemberData(nameof(FivePlayers))]
    public void Explain_TermsSumToResults(PlayerScoringInput input)
    {
        var breakdown = ScoringEngine.Explain(input, Config);

        // CA : somme(poids x valeur) / somme(poids) par evaluation, puis 50/30/20 renormalise
        foreach (var evaluation in breakdown.CurrentAbility.Evaluations)
        {
            evaluation.Attributes.Sum(a => a.Weighted).Should().BeApproximately(evaluation.WeightedSum, 1e-9);
            evaluation.Attributes.Sum(a => a.Weight).Should().BeApproximately(evaluation.TotalWeight, 1e-9);
        }
        var caRecomputed = breakdown.CurrentAbility.Evaluations.Count == 0
            ? 0
            : breakdown.CurrentAbility.Evaluations.Sum(e => e.EffectiveCoefficient * e.EvaluationScore);
        caRecomputed.Should().BeApproximately(breakdown.CurrentAbility.FinalScore, 1e-9);

        // Talent : somme des trois termes (ou renormalisee sans performance)
        var talent = breakdown.Talent;
        var talentSum = talent.PerformanceUsed
            ? talent.WeightCurrent * talent.CurrentAbility
              + talent.WeightPotential * talent.Potential
              + talent.WeightPerformance!.Value * talent.Performance!.Value
            : (talent.WeightCurrent * talent.CurrentAbility
               + talent.WeightPotential * talent.Potential)
              / (talent.WeightCurrent + talent.WeightPotential);
        talentSum.Should().BeApproximately(talent.Result, 1e-9);

        // Confiance : somme des trois termes
        (breakdown.Confidence.EvaluationsTerm + breakdown.Confidence.MatchesTerm
         + breakdown.Confidence.MinutesTerm)
            .Should().BeApproximately(breakdown.Confidence.Result, 1e-9);

        // Risque : 10/blessure + 0,3/jour + 12/zone + age
        (10 * breakdown.InjuryRisk.InjuriesLast12Months
         + 0.3 * breakdown.InjuryRisk.DaysLost12Months
         + 12 * breakdown.InjuryRisk.RecurrentZones
         + breakdown.InjuryRisk.AgeRisk)
            .Should().BeApproximately(
                Math.Clamp(breakdown.InjuryRisk.Result, 0, 100) == breakdown.InjuryRisk.Result
                    ? breakdown.InjuryRisk.Result
                    : Math.Min(100, breakdown.InjuryRisk.Result), 1e-9);

        // Potentiel : CA + marge x (0,5 + 0,5 x facteur), borne 0-100
        if (breakdown.CurrentAbility.Evaluations.Count > 0)
        {
            var expected = Math.Clamp(
                breakdown.Potential.CurrentAbility
                + breakdown.Potential.AgeMargin * (0.5 + 0.5 * breakdown.Potential.TrendFactor), 0, 100);
            expected.Should().BeApproximately(breakdown.Potential.Result, 1e-9);
        }

        // Profil : la regle gagnante est la premiere vraie de la liste
        if (breakdown.Profile.Rules.Count > 0)
        {
            var firstTrue = breakdown.Profile.Rules.First(r => r.Matched);
            firstTrue.Rule.Should().Be(breakdown.Profile.WinningRule);
        }
    }

    [Fact]
    public void Explain_ManualKnownExample()
    {
        var config = DefaultScoringConfig.Create();
        config.Weights[Position.CentralMid] = new Dictionary<AttributeKey, double>
        {
            [AttributeKey.Passing] = 3,
            [AttributeKey.Vision] = 1
        };
        var input = new PlayerScoringInput
        {
            AsOf = AsOf, Age = 20, Position = Position.CentralMid,
            Evaluations =
            [
                new EvaluationSnapshot
                {
                    Date = AsOf.AddMonths(-4),
                    Values = new Dictionary<AttributeKey, int>
                    {
                        [AttributeKey.Passing] = 70, [AttributeKey.Vision] = 50
                    }
                },
                new EvaluationSnapshot
                {
                    Date = AsOf.AddMonths(-1),
                    Values = new Dictionary<AttributeKey, int>
                    {
                        [AttributeKey.Passing] = 80, [AttributeKey.Vision] = 60
                    }
                }
            ],
            Matches = [],
            Injuries = []
        };

        var breakdown = ScoringEngine.Explain(input, config);

        // Evaluation recente : (3x80 + 1x60) / 4 = 75 ; precedente : (3x70 + 1x50) / 4 = 65
        breakdown.CurrentAbility.Evaluations.Should().HaveCount(2);
        breakdown.CurrentAbility.Evaluations[0].EvaluationScore.Should().BeApproximately(75, 1e-9);
        breakdown.CurrentAbility.Evaluations[0].WeightedSum.Should().BeApproximately(300, 1e-9);
        breakdown.CurrentAbility.Evaluations[0].TotalWeight.Should().BeApproximately(4, 1e-9);
        breakdown.CurrentAbility.Evaluations[1].EvaluationScore.Should().BeApproximately(65, 1e-9);
        // CA = (0,5x75 + 0,3x65) / 0,8 = 71,25
        breakdown.CurrentAbility.FinalScore.Should().BeApproximately(71.25, 1e-9);
        breakdown.CurrentAbility.Evaluations[0].EffectiveCoefficient
            .Should().BeApproximately(0.625, 1e-9);
        breakdown.CurrentAbility.Evaluations[1].EffectiveCoefficient
            .Should().BeApproximately(0.375, 1e-9);
    }

    [Fact]
    public void Explain_GoalkeeperBreakdown_UsesSaves()
    {
        var breakdown = ScoringEngine.Explain(Goalkeeper(), Config);
        breakdown.Performance.Should().NotBeNull();
        breakdown.Performance!.IsGoalkeeper.Should().BeTrue();
        breakdown.Performance.Saves.Should().Be(40);
        breakdown.Performance.GoalsConceded.Should().Be(8);
        breakdown.Performance.SaveScore.Should().BeGreaterThan(0);
        breakdown.Performance.WeightRating.Should().Be(0.5);
    }
}
