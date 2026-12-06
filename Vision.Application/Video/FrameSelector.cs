namespace Vision.Application.Video;

// Choix deterministe des instants d'extraction d'images pour l'IA :
// autour des marqueurs (± 1 s) en priorite, complete a intervalle regulier,
// au maximum 20 images, triees et sans doublon.
public static class FrameSelector
{
    public const int MaxFrames = 20;

    public static IReadOnlyList<double> Select(double durationSec,
        IReadOnlyList<double> markerTimesSec, double intervalSec = 4.0, int maxFrames = MaxFrames)
    {
        if (maxFrames <= 0) return [];
        var interval = intervalSec > 0 ? intervalSec : 4.0;

        var markerInstants = new SortedSet<double>();
        foreach (var time in markerTimesSec)
        {
            Add(markerInstants, time - 1, durationSec);
            Add(markerInstants, time, durationSec);
            Add(markerInstants, time + 1, durationSec);
        }

        if (markerInstants.Count >= maxFrames)
            return Evenly(markerInstants.ToList(), maxFrames);

        var regular = new SortedSet<double>();
        if (durationSec > 0)
        {
            for (var t = 0.0; t <= durationSec + 1e-9; t += interval)
                Add(regular, t, durationSec);
            Add(regular, durationSec, durationSec);
        }
        else
        {
            regular.Add(0);
        }

        var selected = new SortedSet<double>(markerInstants);
        var remaining = regular.Where(t => !selected.Contains(t)).ToList();
        foreach (var instant in Evenly(remaining, maxFrames - selected.Count))
            selected.Add(instant);
        return selected.Take(maxFrames).ToList();
    }

    private static void Add(SortedSet<double> set, double time, double durationSec)
    {
        if (time < 0) return;
        var clamped = durationSec > 0 ? Math.Min(time, durationSec) : time;
        set.Add(Math.Round(clamped, 1));
    }

    // Sous-echantillonnage regulier et deterministe d'une liste triee
    private static List<double> Evenly(IReadOnlyList<double> sorted, int take)
    {
        if (take <= 0 || sorted.Count == 0) return [];
        if (sorted.Count <= take) return sorted.ToList();
        if (take == 1) return [sorted[sorted.Count / 2]];

        var result = new List<double>();
        for (var i = 0; i < take; i++)
        {
            var index = (int)Math.Round((double)i * (sorted.Count - 1) / (take - 1));
            var value = sorted[index];
            if (result.Count == 0 || result[^1] != value) result.Add(value);
        }
        return result;
    }
}
