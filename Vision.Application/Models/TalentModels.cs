using Vision.Domain.Entities;
using Vision.Domain.Enums;
namespace Vision.Application.Models;

// Criteres de la page Detection de talents
public class TalentSearchCriteria
{
    public Position? Position { get; set; }
    public int? MaxAge { get; set; }
    public double? MinTalentScore { get; set; }
    public bool OnlyHighPotential { get; set; }
    public bool ExcludeHighInjuryRisk { get; set; }
}

// Classement justifie d'un joueur
public class TalentRanking
{
    public int Rank { get; set; }
    public Player Player { get; set; } = null!;
    public ScoreResult Score { get; set; } = null!;
}
