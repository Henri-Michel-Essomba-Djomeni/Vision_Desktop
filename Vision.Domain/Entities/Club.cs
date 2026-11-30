using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

public class Club
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Country { get; set; } = "";
    public string City { get; set; } = "";
    public ClubLevel Level { get; set; }
    public string? LogoPath { get; set; }
}
