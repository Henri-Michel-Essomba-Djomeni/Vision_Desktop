using Vision.Application.Models;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Performance (PI) calculee sur les 10 derniers matchs d'au moins 20 minutes
public static class PerformanceCalculator
{
    private static readonly Dictionary<Position, double> ProductivityRef = new()
    {
        [Position.Striker] = 0.80, [Position.Winger] = 0.60, [Position.AttackingMid] = 0.50, [Position.CentralMid] = 0.30,
        [Position.FullBack] = 0.20, [Position.DefensiveMid] = 0.15, [Position.CentreBack] = 0.10, [Position.Goalkeeper] = 0.10
    };

    private static readonly Dictionary<Position, double> DefenseRef = new()
    {
        [Position.CentreBack] = 5, [Position.DefensiveMid] = 6, [Position.FullBack] = 4, [Position.CentralMid] = 4,
        [Position.AttackingMid] = 2, [Position.Winger] = 2, [Position.Striker] = 1, [Position.Goalkeeper] = 1
    };

    // (note, productivite, defense, precision de passes)
    private static readonly Dictionary<Position, (double R, double P, double D, double A)> Mix = new()
    {
        [Position.Striker] = (0.35, 0.50, 0.05, 0.10), [Position.Winger] = (0.35, 0.40, 0.10, 0.15),
        [Position.AttackingMid] = (0.35, 0.35, 0.10, 0.20), [Position.CentralMid] = (0.35, 0.20, 0.25, 0.20),
        [Position.DefensiveMid] = (0.35, 0.10, 0.35, 0.20), [Position.FullBack] = (0.35, 0.15, 0.35, 0.15),
        [Position.CentreBack] = (0.35, 0.05, 0.45, 0.15)
    };

    public static double? Compute(IEnumerable<MatchSnapshot> matches, Position position)
    {
        var used = matches.Where(m => m.MinutesPlayed >= 20).OrderByDescending(m => m.Date).Take(10).ToList();
        if (used.Count == 0) return null;

        double minutes = used.Sum(m => (double)m.MinutesPlayed);
        double ratingScore = used.Sum(m => m.Rating * m.MinutesPlayed) / minutes * 10; // moyenne ponderee par les minutes

        if (position == Position.Goalkeeper)
        {
            int saves = used.Sum(m => m.Saves), conceded = used.Sum(m => m.GoalsConceded);
            double saveScore = saves + conceded > 0
                ? Math.Clamp(((double)saves / (saves + conceded) - 0.5) / 0.4 * 100, 0, 100)
                : ratingScore;
            return 0.5 * ratingScore + 0.5 * saveScore;
        }

        double Per90(Func<MatchSnapshot, double> f) => used.Sum(f) / minutes * 90;

        double prod = Per90(m => m.Goals + 0.7 * m.Assists + 0.15 * m.KeyPasses);
        double productivity = Math.Clamp(prod / ProductivityRef[position] * 100, 0, 100);

        double def = Per90(m => m.TacklesWon + m.Interceptions);
        double defensive = Math.Clamp(def / DefenseRef[position] * 100, 0, 100);

        var (wR, wP, wD, wA) = Mix[position];
        int attempted = used.Sum(m => m.PassesAttempted);
        if (attempted >= 20)
        {
            double accuracy = (double)used.Sum(m => m.PassesCompleted) / attempted * 100;
            return wR * ratingScore + wP * productivity + wD * defensive + wA * accuracy;
        }
        // Passes ignorees : son poids est redistribue
        return (wR * ratingScore + wP * productivity + wD * defensive) / (wR + wP + wD);
    }

    // Meme calcul que Compute, avec toutes les valeurs intermediaires
    public static PerformanceBreakdown? Explain(IEnumerable<MatchSnapshot> matches, Position position)
    {
        var used = matches.Where(m => m.MinutesPlayed >= 20).OrderByDescending(m => m.Date).Take(10).ToList();
        if (used.Count == 0) return null;

        double minutes = used.Sum(m => (double)m.MinutesPlayed);
        double ratingScore = used.Sum(m => m.Rating * m.MinutesPlayed) / minutes * 10;

        if (position == Position.Goalkeeper)
        {
            int saves = used.Sum(m => m.Saves), conceded = used.Sum(m => m.GoalsConceded);
            double saveScore = saves + conceded > 0
                ? Math.Clamp(((double)saves / (saves + conceded) - 0.5) / 0.4 * 100, 0, 100)
                : ratingScore;
            return new PerformanceBreakdown(
                true, used.Count, ratingScore,
                null, null, null, null, null, 0, false,
                saves, conceded, saveScore,
                0.5, 0.5, null, null,
                0.5 * ratingScore + 0.5 * saveScore);
        }

        double Per90(Func<MatchSnapshot, double> f) => used.Sum(f) / minutes * 90;

        double prod = Per90(m => m.Goals + 0.7 * m.Assists + 0.15 * m.KeyPasses);
        double productivity = Math.Clamp(prod / ProductivityRef[position] * 100, 0, 100);

        double def = Per90(m => m.TacklesWon + m.Interceptions);
        double defensive = Math.Clamp(def / DefenseRef[position] * 100, 0, 100);

        var (wR, wP, wD, wA) = Mix[position];
        int attempted = used.Sum(m => m.PassesAttempted);
        if (attempted >= 20)
        {
            double accuracy = (double)used.Sum(m => m.PassesCompleted) / attempted * 100;
            return new PerformanceBreakdown(
                false, used.Count, ratingScore,
                prod, productivity, def, defensive, accuracy, attempted, false,
                0, 0, null,
                wR, wP, wD, wA,
                wR * ratingScore + wP * productivity + wD * defensive + wA * accuracy);
        }

        return new PerformanceBreakdown(
            false, used.Count, ratingScore,
            prod, productivity, def, defensive, null, attempted, true,
            0, 0, null,
            wR, wP, wD, wA,
            (wR * ratingScore + wP * productivity + wD * defensive) / (wR + wP + wD));
    }
}
