using System.ComponentModel.DataAnnotations.Schema;
using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

public class Player
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateTime DateOfBirth { get; set; }
    public string Nationality { get; set; } = "";
    public int HeightCm { get; set; }
    public int WeightKg { get; set; }
    public Foot PreferredFoot { get; set; }
    public Position PrimaryPosition { get; set; }
    public Position? SecondaryPosition { get; set; }
    public Guid? CurrentClubId { get; set; }
    public Club? CurrentClub { get; set; }
    public string? PhotoPath { get; set; }
    public PlayerStatus Status { get; set; } = PlayerStatus.Tracked;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped] public string FullName => $"{FirstName} {LastName}";

    // Age a une date donnee (injectable pour les tests)
    public int Age(DateTime asOf)
    {
        var age = asOf.Year - DateOfBirth.Year;
        if (DateOfBirth.Date > asOf.AddYears(-age).Date) age--;
        return age;
    }

    public List<Evaluation> Evaluations { get; set; } = new();
    public List<MatchStat> MatchStats { get; set; } = new();
    public List<CareerEntry> CareerEntries { get; set; } = new();
    public List<Contract> Contracts { get; set; } = new();
    public List<Injury> Injuries { get; set; } = new();
    public List<CareerGoal> Goals { get; set; } = new();
    public List<PlayerNote> Notes { get; set; } = new();
    public List<TalentReport> Reports { get; set; } = new();
    public List<VideoClip> Videos { get; set; } = new();
}
