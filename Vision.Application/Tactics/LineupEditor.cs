namespace Vision.Application.Tactics;

// Poste editable d'une composition (vue de l'editeur, sans interface)
public sealed record EditorSlot(
    int SlotIndex,
    Domain.Enums.Position Position,
    Guid? PlayerId,
    bool IsCaptain,
    bool IsStarter);

// Operations de placement d'un editeur de composition : placer (avec echange
// si le joueur est deja place ailleurs), retirer, designer le capitaine.
// Un joueur ne peut jamais occuper deux postes a la fois.
public static class LineupEditor
{
    // Place le joueur sur le poste vise : s'il etait deja place, les deux
    // joueurs echangent leurs postes (le capitaine suit son joueur) ;
    // sinon le joueur precedemment sur le poste vise est libere.
    public static IReadOnlyList<EditorSlot> Place(IReadOnlyList<EditorSlot> slots,
        int targetSlotIndex, Guid playerId)
    {
        var target = slots.FirstOrDefault(s => s.SlotIndex == targetSlotIndex)
                     ?? throw new InvalidOperationException($"Poste {targetSlotIndex} introuvable.");
        var source = slots.FirstOrDefault(s => s.PlayerId == playerId);

        return slots.Select(slot =>
        {
            if (slot.SlotIndex == targetSlotIndex)
                return slot with { PlayerId = playerId, IsCaptain = source?.IsCaptain ?? false };
            if (source != null && slot.SlotIndex == source.SlotIndex)
                return slot with { PlayerId = target.PlayerId, IsCaptain = target.IsCaptain && target.PlayerId.HasValue };
            return slot;
        }).ToList();
    }

    // Retire le joueur du poste (et le capitanat eventuel)
    public static IReadOnlyList<EditorSlot> Remove(IReadOnlyList<EditorSlot> slots, int slotIndex) =>
        slots.Select(s => s.SlotIndex == slotIndex
            ? s with { PlayerId = null, IsCaptain = false }
            : s).ToList();

    // Designe le capitaine : un seul a la fois, sur un poste occupe
    public static IReadOnlyList<EditorSlot> SetCaptain(IReadOnlyList<EditorSlot> slots, int slotIndex)
    {
        var target = slots.FirstOrDefault(s => s.SlotIndex == slotIndex);
        if (target == null || target.PlayerId == null) return slots;
        return slots.Select(s => s with { IsCaptain = s.SlotIndex == slotIndex }).ToList();
    }

    // Le meme joueur ne doit apparaitre qu'une seule fois
    public static bool HasDuplicate(IReadOnlyList<EditorSlot> slots) =>
        slots.Where(s => s.PlayerId.HasValue)
            .GroupBy(s => s.PlayerId!.Value)
            .Any(g => g.Count() > 1);

    // Applique une proposition automatique aux postes (titulaires et banc)
    public static IReadOnlyList<EditorSlot> ApplySuggestion(IReadOnlyList<EditorSlot> slots,
        LineupSuggestion suggestion)
    {
        var result = slots.ToList();
        for (var i = 0; i < result.Count; i++)
        {
            var slot = result[i];
            if (slot.IsStarter)
            {
                var suggested = suggestion.Starters.FirstOrDefault(s => s.SlotIndex == slot.SlotIndex);
                result[i] = slot with
                {
                    PlayerId = suggested?.PlayerId,
                    IsCaptain = suggested != null && suggested.PlayerId == suggestion.CaptainPlayerId
                };
            }
        }

        var bench = result.Where(s => !s.IsStarter).OrderBy(s => s.SlotIndex).ToList();
        for (var i = 0; i < bench.Count; i++)
        {
            var slot = bench[i];
            var index = result.FindIndex(s => s.SlotIndex == slot.SlotIndex);
            result[index] = slot with
            {
                PlayerId = i < suggestion.Bench.Count ? suggestion.Bench[i].PlayerId : null,
                IsCaptain = false
            };
        }
        return result;
    }
}
