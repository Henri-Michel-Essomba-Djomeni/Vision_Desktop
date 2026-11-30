using Vision.Domain.Enums;
namespace Vision.Application.Models;

// Joueur compare avec ses valeurs sur les axes du radar et ses notes par 90
public class ComparisonPlayer
{
    public Guid PlayerId { get; set; }
    public string FullName { get; set; } = "";
    public Position Position { get; set; }
    public int Age { get; set; }
    public ScoreResult Score { get; set; } = null!;
    public IReadOnlyList<double> AxisValues { get; set; } = Array.Empty<double>();
    public double GoalsPer90 { get; set; }
    public double AssistsPer90 { get; set; }
}

public record BiggestEdge(string Axis, string PlayerName, double Delta, string Text);

public class ComparisonResult
{
    public IReadOnlyList<string> Axes { get; set; } = Array.Empty<string>();
    public IReadOnlyList<ComparisonPlayer> Players { get; set; } = Array.Empty<ComparisonPlayer>();
    public IReadOnlyList<int> AttributesWon { get; set; } = Array.Empty<int>();
    public IReadOnlyList<BiggestEdge> BiggestEdges { get; set; } = Array.Empty<BiggestEdge>();
}
