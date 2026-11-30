using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

// Instantane historise du score d'un joueur
public class TalentReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public double CurrentAbility { get; set; }
    public double Potential { get; set; }
    public double? Performance { get; set; }
    public double TalentScore { get; set; }
    public double Confidence { get; set; }
    public double InjuryRisk { get; set; }
    public PlayerProfile Profile { get; set; }
    public string Archetype { get; set; } = "";
    public Recommendation Recommendation { get; set; }
    public string JustificationJson { get; set; } = "[]";
}
