using Vision.Domain.Enums;

namespace Vision.Application.Tactics;

// Validation d'une composition : erreurs bloquantes (nombre de titulaires,
// gardien unique, doublons, capitaine) et avertissements (joueur indisponible)
public static class LineupValidator
{
    public static LineupValidation Validate(IReadOnlyList<SlotAssignment> starters,
        IReadOnlyDictionary<Guid, AvailabilityStatus> availability)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var filled = starters.Where(s => s.PlayerId.HasValue).ToList();

        if (filled.Count != 11)
            errors.Add($"Exactement 11 titulaires sont requis ({filled.Count} fourni(s)).");

        var keepers = filled.Count(s => s.Position == Position.Goalkeeper);
        if (keepers != 1)
            errors.Add($"Un seul gardien titulaire est requis ({keepers} fourni(s)).");

        foreach (var group in filled.GroupBy(s => s.PlayerId!.Value).Where(g => g.Count() > 1))
            errors.Add($"Joueur en double dans la composition : {group.Key}.");

        var captains = filled.Count(s => s.IsCaptain);
        if (captains != 1)
            errors.Add($"Un capitaine doit être désigné parmi les titulaires ({captains} désigné(s)).");

        foreach (var slot in filled)
        {
            if (availability.TryGetValue(slot.PlayerId!.Value, out var status)
                && status == AvailabilityStatus.Unavailable)
                warnings.Add($"Joueur indisponible aligné : {slot.PlayerId} (à confirmer par le staff).");
        }

        return new LineupValidation(errors.Count == 0, errors, warnings);
    }
}
