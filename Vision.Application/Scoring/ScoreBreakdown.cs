using Vision.Domain.Enums;
using Vision.Application.Models;

namespace Vision.Application.Scoring;

// Detail complet d'un calcul de score : chaque valeur intermediaire reelle,
// pour expliquer et defendre chaque chiffre (le resultat reste celui de Compute)
public sealed record WeightedAttributeBreakdown(
    AttributeKey Attribute, double Weight, double Value, double Weighted);

public sealed record EvaluationBreakdown(
    DateTime Date,
    IReadOnlyList<WeightedAttributeBreakdown> Attributes,
    double WeightedSum,
    double TotalWeight,
    double EvaluationScore,
    double RecencyCoefficient,
    double EffectiveCoefficient);

public sealed record CurrentAbilityBreakdown(
    IReadOnlyList<EvaluationBreakdown> Evaluations,
    double FinalScore);

public sealed record PotentialBreakdown(
    int Age,
    int AgeMargin,
    double? SlopePer6Months,
    double TrendFactor,
    double CurrentAbility,
    double Result);

public sealed record PerformanceBreakdown(
    bool IsGoalkeeper,
    int MatchesUsed,
    double RatingScore,
    double? ProductivityRaw,
    double? ProductivityScore,
    double? DefensiveRaw,
    double? DefensiveScore,
    double? PassAccuracy,
    int PassesAttempted,
    bool PassesIgnored,
    int Saves,
    int GoalsConceded,
    double? SaveScore,
    double WeightRating,
    double? WeightProductivity,
    double? WeightDefense,
    double? WeightAccuracy,
    double Result);

public sealed record TalentBreakdown(
    double WeightCurrent,
    double WeightPotential,
    double? WeightPerformance,
    double CurrentAbility,
    double Potential,
    double? Performance,
    bool PerformanceUsed,
    double Result);

public sealed record ConfidenceBreakdown(
    double EvaluationsTerm,
    double MatchesTerm,
    double MinutesTerm,
    double Result);

public sealed record InjuryRiskBreakdown(
    int InjuriesLast12Months,
    double DaysLost12Months,
    int RecurrentZones,
    double AgeRisk,
    double Result,
    RiskLevel Level);

// Une regle de classification avec son verdict (la premiere vraie gagne)
public sealed record RuleOutcome(string Rule, bool Matched);

public sealed record ProfileBreakdown(
    IReadOnlyList<RuleOutcome> Rules,
    PlayerProfile Profile,
    string WinningRule);

public sealed record RecommendationBreakdown(
    Recommendation Value,
    string Rule);

public sealed record ScoreBreakdown(
    CurrentAbilityBreakdown CurrentAbility,
    PotentialBreakdown Potential,
    PerformanceBreakdown? Performance,
    TalentBreakdown Talent,
    ConfidenceBreakdown Confidence,
    InjuryRiskBreakdown InjuryRisk,
    ProfileBreakdown Profile,
    RecommendationBreakdown Recommendation,
    ScoreResult Result);
