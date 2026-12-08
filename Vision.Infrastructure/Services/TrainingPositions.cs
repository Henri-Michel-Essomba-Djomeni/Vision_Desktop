using Vision.Domain.Enums;

namespace Vision.Infrastructure.Services;

// Conversion des postes cibles d'une seance (enum names separes par des virgules)
internal static class TrainingPositions
{
    public static string Join(IEnumerable<Position> positions) =>
        string.Join(",", positions.Distinct().Select(p => p.ToString()));

    public static IReadOnlyList<Position> Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => Enum.TryParse<Position>(s, ignoreCase: true, out var position)
                ? position
                : (Position?)null)
            .Where(p => p.HasValue)
            .Select(p => p!.Value)
            .Distinct()
            .ToList();
    }

    public static string TypeLabel(TrainingType type) => type switch
    {
        TrainingType.Physical => "physique",
        TrainingType.Technical => "technique",
        TrainingType.Recovery => "récupération",
        _ => "tactique"
    };
}
