using Vision.Domain.Enums;

namespace Vision.Application.Models;

// Donnees d'entree d'un joueur pour le benchmark (aucune identite exploitable
// n'est requise par le calcul : seul l'Id sert a exclure le joueur lui-meme).
public sealed record BenchmarkPlayerInput(
    Guid Id,
    Position Position,
    int AgeYears,
    int HeightCm,
    bool IsArchived,
    double CurrentAbility,
    double Potential,
    double? Performance,
    double TalentScore,
    double Progress3Months,
    IReadOnlyDictionary<AttributeKey, double> Radar,
    double GoalsPer90,
    double AssistsPer90,
    double? PassAccuracy)
{
    // Nom complet reserve a la version staff : jamais copie dans BenchmarkResult
    public string FullNameForStaff { get; init; } = "";
}

// Agregat d'un indicateur : jamais de valeur individuelle d'un autre joueur
public sealed record BenchmarkIndicator(
    string Key,
    string Label,
    double PlayerValue,
    double CohortMean,
    double CohortMedian,
    double Percentile,
    string BandLabel);

// Resultat anonyme : uniquement des agregats (aucun Guid, aucun nom)
public sealed record BenchmarkResult(
    int SampleSize,
    IReadOnlyList<string> CriteriaUsed,
    IReadOnlyList<string> WidenedSteps,
    bool IsSufficient,
    IReadOnlyList<BenchmarkIndicator> Indicators);

// Membre de cohorte pour la version staff uniquement (permission requise)
public sealed record BenchmarkCohortMember(
    Guid PlayerId,
    string FullName,
    string PositionLabel,
    int AgeYears);

// Version staff : resultat agrege + liste nominative de la cohorte
public sealed record BenchmarkStaffView(
    BenchmarkResult Benchmark,
    IReadOnlyList<BenchmarkCohortMember> Cohort);
