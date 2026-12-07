using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Domain.Enums;

namespace Vision.Application.Benchmark;

public interface IPeerBenchmarkService
{
    BenchmarkResult Compute(BenchmarkPlayerInput target, IReadOnlyList<BenchmarkPlayerInput> population,
        int minCohort = 5);

    // Cohorte retenue apres elargissements eventuels (version staff uniquement)
    IReadOnlyList<BenchmarkPlayerInput> SelectCohort(BenchmarkPlayerInput target,
        IReadOnlyList<BenchmarkPlayerInput> population, int minCohort = 5);
}

// Benchmark anonyme deterministe : cohortes par poste/age/taille avec
// elargissement progressif documente, percentiles et bandes (« nettement
// au-dessus » >= 90, « au-dessus » >= 65, « dans la moyenne » >= 35,
// « en dessous » >= 10, sinon « nettement en dessous »).
public sealed class PeerBenchmarkService : IPeerBenchmarkService
{
    public const int DefaultMinCohort = 5;

    public BenchmarkResult Compute(BenchmarkPlayerInput target, IReadOnlyList<BenchmarkPlayerInput> population,
        int minCohort = DefaultMinCohort)
    {
        var (cohort, chosen) = ChooseCohort(target, population, minCohort);
        var steps = BuildSteps(target);

        if (chosen < 0)
        {
            return new BenchmarkResult(
                SampleSize: cohort.Count,
                CriteriaUsed: steps[^1].Criteria,
                WidenedSteps: steps.Skip(1).Select(s => s.Widened!).ToList(),
                IsSufficient: false,
                Indicators: []);
        }

        var widened = steps.Skip(1).Take(chosen)
            .Select(s => s.Widened!)
            .ToList();
        var indicators = BuildIndicators(target, cohort);
        return new BenchmarkResult(
            SampleSize: cohort.Count,
            CriteriaUsed: steps[chosen].Criteria,
            WidenedSteps: widened,
            IsSufficient: true,
            Indicators: indicators);
    }

    public IReadOnlyList<BenchmarkPlayerInput> SelectCohort(BenchmarkPlayerInput target,
        IReadOnlyList<BenchmarkPlayerInput> population, int minCohort = DefaultMinCohort) =>
        ChooseCohort(target, population, minCohort).Cohort;

    private static (List<BenchmarkPlayerInput> Cohort, int Chosen) ChooseCohort(
        BenchmarkPlayerInput target, IReadOnlyList<BenchmarkPlayerInput> population, int minCohort)
    {
        var eligible = population
            .Where(p => p.Id != target.Id && !p.IsArchived)
            .ToList();
        var steps = BuildSteps(target);
        List<BenchmarkPlayerInput> cohort = [];
        for (var i = 0; i < steps.Count; i++)
        {
            cohort = eligible.Where(steps[i].Filter).ToList();
            if (cohort.Count >= minCohort)
                return (cohort, i);
        }
        return (cohort, -1);
    }

    private sealed record Step(string[] Criteria, string? Widened, Func<BenchmarkPlayerInput, bool> Filter);

    private static IReadOnlyList<Step> BuildSteps(BenchmarkPlayerInput target)
    {
        bool SamePosition(BenchmarkPlayerInput p) => p.Position == target.Position;
        return
        [
            new Step(
                ["Même poste", "Âge ± 1 an", "Taille ± 5 cm"], null,
                p => SamePosition(p) && Math.Abs(p.AgeYears - target.AgeYears) <= 1 &&
                     Math.Abs(p.HeightCm - target.HeightCm) <= 5),
            new Step(
                ["Même poste", "Âge ± 1 an"], "Taille retirée",
                p => SamePosition(p) && Math.Abs(p.AgeYears - target.AgeYears) <= 1),
            new Step(
                ["Même poste", "Âge ± 2 ans"], "Âge élargi à ± 2 ans",
                p => SamePosition(p) && Math.Abs(p.AgeYears - target.AgeYears) <= 2),
            new Step(
                ["Même poste", "Âge ± 3 ans"], "Âge élargi à ± 3 ans",
                p => SamePosition(p) && Math.Abs(p.AgeYears - target.AgeYears) <= 3),
            new Step(
                ["Même poste"], "Poste seul",
                SamePosition)
        ];
    }

    private static List<BenchmarkIndicator> BuildIndicators(BenchmarkPlayerInput target,
        IReadOnlyList<BenchmarkPlayerInput> cohort)
    {
        var definitions = new List<(string Key, string Label, Func<BenchmarkPlayerInput, double?> Get)>
        {
            ("niveau", "Niveau actuel", p => p.CurrentAbility),
            ("potentiel", "Potentiel", p => p.Potential),
            ("performance", "Performance", p => p.Performance),
            ("talent", "Score de talent", p => p.TalentScore),
            ("progression3mois", "Progression sur 3 mois", p => p.Progress3Months)
        };

        var axisLabels = RadarProfile.Axes(target.Position);
        for (var i = 0; i < axisLabels.Count; i++)
        {
            var index = i;
            definitions.Add(($"radar:{index}", axisLabels[index],
                p => RadarProfile.Values(p.Radar, p.Position)[index]));
        }

        definitions.Add(("buts90", "Buts par 90 minutes", p => p.GoalsPer90));
        definitions.Add(("passes90", "Passes décisives par 90 minutes", p => p.AssistsPer90));
        definitions.Add(("precisionPasses", "Précision de passes", p => p.PassAccuracy));

        var indicators = new List<BenchmarkIndicator>();
        foreach (var (key, label, get) in definitions)
        {
            var playerValue = get(target);
            if (!playerValue.HasValue) continue;
            var values = cohort.Select(get).Where(v => v.HasValue).Select(v => v!.Value).ToList();
            if (values.Count == 0) continue;

            indicators.Add(new BenchmarkIndicator(
                key,
                label,
                playerValue.Value,
                values.Average(),
                Median(values),
                Percentile(values, playerValue.Value),
                BandFor(Percentile(values, playerValue.Value))));
        }
        return indicators;
    }

    // Percentile : part de la cohorte strictement en dessous, les egalites comptent pour moitie
    public static double Percentile(IReadOnlyList<double> values, double playerValue)
    {
        if (values.Count == 0) return 50;
        var below = values.Count(v => v < playerValue);
        var equal = values.Count(v => v == playerValue);
        return (below + 0.5 * equal) / values.Count * 100.0;
    }

    public static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }

    public static string BandFor(double percentile) => percentile switch
    {
        >= 90 => "nettement au-dessus",
        >= 65 => "au-dessus",
        >= 35 => "dans la moyenne",
        >= 10 => "en dessous",
        _ => "nettement en dessous"
    };
}
