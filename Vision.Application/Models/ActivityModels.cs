namespace Vision.Application.Models;

// Activite d'un jour : matchs, evaluations et variation du niveau ce jour-la.
// Intensite = matchs + evaluations + 1 si le niveau a varie ce jour-la.
public sealed record ActivityDayInfo(
    DateTime Date,
    int Matches,
    int Evaluations,
    double ScoreDelta,
    int Intensity);

// Periode complete demandee par le calendrier d'activite (jours vides inclus)
public sealed record ActivityRangeInfo(
    Guid PlayerId,
    DateTime From,
    DateTime To,
    IReadOnlyList<ActivityDayInfo> Days);
