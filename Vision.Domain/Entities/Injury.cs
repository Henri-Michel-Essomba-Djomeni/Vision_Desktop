using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

public class Injury
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public string Type { get; set; } = "";
    public string BodyPart { get; set; } = "";
    public InjurySeverity Severity { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime ExpectedReturn { get; set; }
    public DateTime? ActualReturn { get; set; }
    public string? Notes { get; set; }
}
