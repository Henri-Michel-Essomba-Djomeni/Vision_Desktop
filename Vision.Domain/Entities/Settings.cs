using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

public class ScoringWeight
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Position Position { get; set; }
    public AttributeKey Attribute { get; set; }
    public double Weight { get; set; }
}

public class ScoringSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = "";
    public double Value { get; set; }
}
