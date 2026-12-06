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

// Reglage propre a un utilisateur (par exemple la lecture vocale activee ou non)
public class AppSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

