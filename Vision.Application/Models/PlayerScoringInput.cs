using Vision.Domain.Enums;
namespace Vision.Application.Models;

public class EvaluationSnapshot
{
    public DateTime Date { get; set; }
    public Dictionary<AttributeKey, int> Values { get; set; } = new();
}

public class MatchSnapshot
{
    public DateTime Date { get; set; }
    public int MinutesPlayed { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int Shots { get; set; }
    public int ShotsOnTarget { get; set; }
    public int KeyPasses { get; set; }
    public int PassesAttempted { get; set; }
    public int PassesCompleted { get; set; }
    public int DribblesAttempted { get; set; }
    public int DribblesWon { get; set; }
    public int TacklesWon { get; set; }
    public int Interceptions { get; set; }
    public int Saves { get; set; }
    public int GoalsConceded { get; set; }
    public int YellowCards { get; set; }
    public int RedCards { get; set; }
    public double Rating { get; set; }
}

public class InjurySnapshot
{
    public string BodyPart { get; set; } = "";
    public InjurySeverity Severity { get; set; }
    public DateTime StartDate { get; set; }
    public int DaysLost { get; set; }
    public bool IsActive { get; set; }
}

public class PlayerScoringInput
{
    public DateTime AsOf { get; set; } = DateTime.Today; // injectable pour les tests
    public int Age { get; set; }
    public Position Position { get; set; }
    public List<EvaluationSnapshot> Evaluations { get; set; } = new();
    public List<MatchSnapshot> Matches { get; set; } = new();
    public List<InjurySnapshot> Injuries { get; set; } = new();
    public Dictionary<AttributeKey, double>? PeerAverages { get; set; }
}
