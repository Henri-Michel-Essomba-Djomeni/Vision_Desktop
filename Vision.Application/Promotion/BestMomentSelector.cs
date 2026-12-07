namespace Vision.Application.Promotion;

// Candidat au classement des meilleurs moments (donnees pures, sans entites)
public sealed record BestMomentCandidate(
    Guid ClipId,
    bool IsBestMoment,
    int PositiveMarkers,
    DateTime RecordedAt);

// Proposition automatique des meilleurs clips : moments marques d'abord,
// puis nombre de marqueurs positifs, puis les plus recents. Deterministe.
public static class BestMomentSelector
{
    public static IReadOnlyList<Guid> Select(IReadOnlyList<BestMomentCandidate> candidates, int max = 3)
    {
        if (max <= 0) return [];
        return candidates
            .OrderByDescending(c => c.IsBestMoment)
            .ThenByDescending(c => c.PositiveMarkers)
            .ThenByDescending(c => c.RecordedAt)
            .ThenBy(c => c.ClipId)
            .Take(max)
            .Select(c => c.ClipId)
            .ToList();
    }
}
