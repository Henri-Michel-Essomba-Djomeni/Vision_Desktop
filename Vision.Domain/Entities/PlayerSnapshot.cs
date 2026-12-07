namespace Vision.Domain.Entities;

// Instantane quotidien des scores d'un joueur (historique de progression)
public class PlayerSnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public DateTime Date { get; set; }
    public double CurrentAbility { get; set; }
    public double Potential { get; set; }
    public double? Performance { get; set; }
    public double TalentScore { get; set; }
    public double Confidence { get; set; }
    public double InjuryRisk { get; set; }
}
