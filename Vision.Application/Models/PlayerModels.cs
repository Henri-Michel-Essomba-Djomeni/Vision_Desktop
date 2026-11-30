using Vision.Domain.Entities;
using Vision.Domain.Enums;
namespace Vision.Application.Models;

public enum PlayerSortBy { Score, Name, Age, Position }

public class PlayerFilter
{
    public string SearchText { get; set; } = "";
    public Position? Position { get; set; }
    public int? MinAge { get; set; }
    public int? MaxAge { get; set; }
    public PlayerStatus? Status { get; set; }
    public Guid? ClubId { get; set; }
    public PlayerSortBy SortBy { get; set; } = PlayerSortBy.Score;
    public bool Descending { get; set; } = true;
}

public record PlayerListItem(Guid Id, string FullName, int Age, Position Position, string ClubName, Foot Foot,
    double TalentScore, PlayerProfile Profile, PlayerStatus Status);

// Dossier complet d'un joueur avec son score calcule
public class PlayerProfileData
{
    public Player Player { get; set; } = null!;
    public ScoreResult Score { get; set; } = null!;
    public string ClubName { get; set; } = "Sans club";
    public DateTime? ContractEnd { get; set; }
    public Dictionary<AttributeKey, double> Attributes { get; set; } = new();
}
