using Vision.Domain.Enums;
namespace Vision.Application.Models;

public enum JustificationKind { Info, Positive, Warning, Text }

public record JustificationItem(JustificationKind Kind, string Text);
public record AttributeDelta(AttributeKey Attribute, double Value, double DeltaVsPeers);

public class ScoreResult
{
    public double CurrentAbility { get; set; }
    public double Potential { get; set; }
    public double? Performance { get; set; }
    public double TalentScore { get; set; }
    public double Confidence { get; set; }
    public double InjuryRisk { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public PlayerProfile Profile { get; set; }
    public string Archetype { get; set; } = "";
    public Recommendation Recommendation { get; set; }
    public List<AttributeDelta> Strengths { get; set; } = new();
    public List<AttributeDelta> Weaknesses { get; set; } = new();
    public List<JustificationItem> Justification { get; set; } = new();
}
