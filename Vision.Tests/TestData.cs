using Vision.Application.Models;
using Vision.Domain.Enums;
namespace Vision.Tests;

internal static class TestData
{
    public static readonly DateTime Now = new(2026, 11, 30);

    // Evaluation ou tous les attributs ont la meme valeur
    public static EvaluationSnapshot Flat(DateTime date, int value) => new()
    {
        Date = date,
        Values = Enum.GetValues<AttributeKey>().ToDictionary(k => k, _ => value)
    };

    public static PlayerScoringInput Input(Position pos, int age, params EvaluationSnapshot[] evals) => new()
    {
        AsOf = Now, Age = age, Position = pos, Evaluations = evals.ToList()
    };

    public static MatchSnapshot Match(int daysAgo = 7, int minutes = 90, double rating = 6, int goals = 0, int assists = 0,
        int keyPasses = 0, int passesAttempted = 0, int passesCompleted = 0, int saves = 0, int conceded = 0) => new()
    {
        Date = Now.AddDays(-daysAgo), MinutesPlayed = minutes, Rating = rating, Goals = goals, Assists = assists,
        KeyPasses = keyPasses, PassesAttempted = passesAttempted, PassesCompleted = passesCompleted,
        Saves = saves, GoalsConceded = conceded
    };

    public static InjurySnapshot Injury(string part, int daysAgo, int daysLost, bool active = false) => new()
    {
        BodyPart = part, Severity = InjurySeverity.Minor, StartDate = Now.AddDays(-daysAgo), DaysLost = daysLost, IsActive = active
    };
}
