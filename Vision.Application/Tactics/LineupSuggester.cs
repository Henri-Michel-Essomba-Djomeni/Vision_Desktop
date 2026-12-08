using System.Globalization;
using Vision.Domain.Enums;

namespace Vision.Application.Tactics;

// Proposition automatique du onze : glouton (postes les plus contraints
// d'abord) puis amelioration locale deterministe (remplacements, echanges,
// deplacements). Malus : poste secondaire -8, reserve -12. Les joueurs
// indisponibles ne sont jamais alignes ; egalites departagees par identifiant.
public static class LineupSuggester
{
    private const double SecondaryPenalty = 8;
    private const double ReservePenalty = 12;
    private const double Epsilon = 0.001;

    public static LineupSuggestion Suggest(Formation formation,
        IReadOnlyList<SuggestPlayerInput> players)
    {
        var candidates = players
            .Where(p => p.Availability != AvailabilityStatus.Unavailable)
            .ToList();
        var slots = formation.Starters;
        var n = slots.Count;

        // Score effectif de chaque candidat pour chaque poste (null si non eligible)
        double? Effective(int slot, int player)
        {
            var p = candidates[player];
            var position = slots[slot].Position;
            var primary = p.Position == position;
            var secondary = p.SecondaryPosition == position && !primary;
            if (!primary && !secondary) return null;
            return p.TalentScore - (secondary ? SecondaryPenalty : 0)
                   - (p.Availability == AvailabilityStatus.Reserve ? ReservePenalty : 0);
        }

        int CompareCandidates(int a, int b, int slot)
        {
            var ea = Effective(slot, a) ?? double.NegativeInfinity;
            var eb = Effective(slot, b) ?? double.NegativeInfinity;
            var byScore = eb.CompareTo(ea);
            if (byScore != 0) return byScore;
            var byTalent = candidates[b].TalentScore.CompareTo(candidates[a].TalentScore);
            if (byTalent != 0) return byTalent;
            return candidates[a].Id.CompareTo(candidates[b].Id);
        }

        // Glouton : postes avec le moins de candidats eligibles d'abord
        var assignment = new int[n];
        Array.Fill(assignment, -1);
        var used = new bool[candidates.Count];
        var slotOrder = Enumerable.Range(0, n)
            .OrderBy(s => Enumerable.Range(0, candidates.Count).Count(p => Effective(s, p).HasValue))
            .ThenBy(s => slots[s].Index)
            .ToList();
        foreach (var slot in slotOrder)
        {
            var best = -1;
            for (var p = 0; p < candidates.Count; p++)
            {
                if (used[p] || !Effective(slot, p).HasValue) continue;
                if (best < 0 || CompareCandidates(p, best, slot) < 0) best = p;
            }
            if (best >= 0)
            {
                assignment[slot] = best;
                used[best] = true;
            }
        }

        Improve(assignment, used, slots.Count, candidates.Count, Effective, CompareCandidates);

        var starters = new List<SuggestedSlot>();
        for (var s = 0; s < n; s++)
        {
            var slot = slots[s];
            starters.Add(assignment[s] >= 0
                ? new SuggestedSlot(slot.Index, slot.Position, slot.X, slot.Y,
                    candidates[assignment[s]].Id, Effective(s, assignment[s]),
                    Justify(candidates[assignment[s]], slot.Position))
                : new SuggestedSlot(slot.Index, slot.Position, slot.X, slot.Y,
                    null, null, "Aucun joueur disponible pour ce poste"));
        }

        var bench = BuildBench(formation, candidates, used);

        Guid? captain = null;
        var captainText = "Aucun titulaire pour le capitanat";
        var captainCandidate = starters
            .Where(s => s.PlayerId.HasValue)
            .Select(s => candidates.First(p => p.Id == s.PlayerId!.Value))
            .OrderByDescending(p => p.Attributes.GetValueOrDefault(AttributeKey.Leadership))
            .ThenByDescending(p => p.TalentScore)
            .ThenBy(p => p.Id)
            .FirstOrDefault();
        if (captainCandidate != null)
        {
            captain = captainCandidate.Id;
            var leadership = Math.Round(
                captainCandidate.Attributes.GetValueOrDefault(AttributeKey.Leadership));
            captainText = $"Capitaine : meilleur Leadership ({leadership:0}) parmi les titulaires";
        }

        return new LineupSuggestion(formation.Code, starters, bench, captain, captainText);
    }

    // Recherche locale : meilleur mouvement ameliorant a chaque tour, jusqu'a
    // l'optimum local. Mouvements enumeres dans un ordre deterministe fixe.
    private static void Improve(int[] assignment, bool[] used, int slotCount, int playerCount,
        Func<int, int, double?> effective,
        Func<int, int, int, int> compareCandidates)
    {
        double Score(int slot) => assignment[slot] >= 0
            ? effective(slot, assignment[slot]) ?? 0
            : 0;

        for (var round = 0; round < 100; round++)
        {
            var bestDelta = Epsilon;
            Action? bestMove = null;

            // Remplacement par un candidat libre
            for (var slot = 0; slot < slotCount; slot++)
            {
                if (assignment[slot] < 0) continue;
                for (var p = 0; p < playerCount; p++)
                {
                    if (used[p]) continue;
                    var eff = effective(slot, p);
                    if (!eff.HasValue) continue;
                    var delta = eff.Value - Score(slot);
                    if (delta > bestDelta)
                    {
                        bestDelta = delta;
                        var target = slot;
                        var incoming = p;
                        bestMove = () =>
                        {
                            used[assignment[target]] = false;
                            assignment[target] = incoming;
                            used[incoming] = true;
                        };
                    }
                }
            }

            // Echange entre deux postes
            for (var i = 0; i < slotCount; i++)
            for (var j = i + 1; j < slotCount; j++)
            {
                if (assignment[i] < 0 || assignment[j] < 0) continue;
                var ei = effective(j, assignment[i]);
                var ej = effective(i, assignment[j]);
                if (!ei.HasValue || !ej.HasValue) continue;
                var delta = ei.Value + ej.Value - Score(i) - Score(j);
                if (delta > bestDelta)
                {
                    bestDelta = delta;
                    var a = i;
                    var b = j;
                    bestMove = () => (assignment[a], assignment[b]) =
                        (assignment[b], assignment[a]);
                }
            }

            // Deplacement : un joueur change de poste, le poste libere est
            // refills par le meilleur candidat libre (y compris le deplace)
            for (var i = 0; i < slotCount; i++)
            for (var j = 0; j < slotCount; j++)
            {
                if (i == j || assignment[i] < 0 || assignment[j] < 0) continue;
                var moved = effective(j, assignment[i]);
                if (!moved.HasValue) continue;
                var displaced = assignment[j];
                var refill = -1;
                double refillScore = 0;
                for (var p = 0; p < playerCount; p++)
                {
                    if (used[p] && p != displaced) continue;
                    var eff = effective(i, p);
                    if (!eff.HasValue) continue;
                    if (refill < 0 || eff.Value > refillScore
                        || (Math.Abs(eff.Value - refillScore) <= Epsilon
                            && compareCandidates(p, refill, i) < 0))
                    {
                        refill = p;
                        refillScore = eff.Value;
                    }
                }
                if (refill < 0) continue;
                var delta = moved.Value + refillScore - Score(i) - Score(j);
                if (delta > bestDelta)
                {
                    bestDelta = delta;
                    var from = i;
                    var to = j;
                    var incoming = refill;
                    bestMove = () =>
                    {
                        var freed = assignment[to];
                        assignment[to] = assignment[from];
                        assignment[from] = incoming;
                        used[freed] = false;
                        used[incoming] = true;
                    };
                }
            }

            if (bestMove == null) return;
            bestMove();
        }
    }

    // 7 remplacants : disponibles d'abord (talent decroissant), gardien garanti
    private static List<SuggestedSlot> BuildBench(Formation formation,
        List<SuggestPlayerInput> candidates, bool[] used)
    {
        var remaining = Enumerable.Range(0, candidates.Count)
            .Where(p => !used[p])
            .OrderBy(p => candidates[p].Availability == AvailabilityStatus.Reserve ? 1 : 0)
            .ThenByDescending(p => candidates[p].TalentScore)
            .ThenBy(p => candidates[p].Id)
            .ToList();

        var take = Math.Min(formation.BenchPositions.Count, remaining.Count);
        var chosen = remaining.Take(take).ToList();
        if (chosen.Count > 0 && chosen.All(p => candidates[p].Position != Position.Goalkeeper))
        {
            var keeper = remaining.FirstOrDefault(p => candidates[p].Position == Position.Goalkeeper, -1);
            if (keeper >= 0)
            {
                chosen[^1] = keeper;
                chosen = chosen
                    .OrderBy(p => candidates[p].Availability == AvailabilityStatus.Reserve ? 1 : 0)
                    .ThenByDescending(p => candidates[p].TalentScore)
                    .ThenBy(p => candidates[p].Id)
                    .ToList();
            }
        }

        var bench = new List<SuggestedSlot>();
        for (var i = 0; i < chosen.Count; i++)
        {
            var player = candidates[chosen[i]];
            var x = chosen.Count == 1 ? 0.5 : 0.1 + 0.8 * i / (chosen.Count - 1);
            bench.Add(new SuggestedSlot(
                11 + i,
                formation.BenchPositions[i],
                x,
                0.95,
                player.Id,
                player.TalentScore,
                player.Availability == AvailabilityStatus.Reserve
                    ? "Remplaçant (réserve)"
                    : "Remplaçant disponible"));
        }
        return bench;
    }

    private static string Justify(SuggestPlayerInput player, Position slotPosition)
    {
        var talent = Math.Round(player.TalentScore).ToString("0", CultureInfo.InvariantCulture);
        var primary = player.Position == slotPosition;
        return (primary, player.Availability) switch
        {
            (true, AvailabilityStatus.Available) => $"meilleur niveau du poste : {talent}, disponible",
            (true, _) => $"réserve (malus de 12 points) : {talent}",
            (false, AvailabilityStatus.Available) => $"poste secondaire (malus de 8 points) : {talent}, disponible",
            _ => $"réserve en poste secondaire (malus de 20 points) : {talent}"
        };
    }
}
