namespace Vision.Domain.Entities;

public class MatchStat
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public DateTime Date { get; set; }
    public string Opponent { get; set; } = "";
    public string Competition { get; set; } = "";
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
    public double Rating { get; set; } // 0 a 10
}
