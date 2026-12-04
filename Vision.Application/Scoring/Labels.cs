using System.Globalization;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Libelles francais utilises par la justification et l'interface
public static class Labels
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("fr-FR");

    public static string Attribute(AttributeKey k) => k switch
    {
        AttributeKey.Finishing => "Finition", AttributeKey.Passing => "Passes", AttributeKey.Dribbling => "Dribble",
        AttributeKey.BallControl => "Contrôle de balle", AttributeKey.Crossing => "Centres", AttributeKey.Pace => "Vitesse",
        AttributeKey.Stamina => "Endurance", AttributeKey.Strength => "Force", AttributeKey.Agility => "Agilité",
        AttributeKey.Jumping => "Détente", AttributeKey.Vision => "Vision du jeu", AttributeKey.Decisions => "Prise de décision",
        AttributeKey.Composure => "Sang-froid", AttributeKey.WorkRate => "Volume de jeu", AttributeKey.Leadership => "Leadership",
        AttributeKey.Tackling => "Tacles", AttributeKey.Marking => "Marquage", AttributeKey.Interception => "Interceptions",
        AttributeKey.Reflexes => "Réflexes", AttributeKey.Handling => "Prise de balle", AttributeKey.AerialCommand => "Jeu aérien",
        AttributeKey.Distribution => "Relance", _ => k.ToString()
    };

    public static string Position(Position p) => p switch
    {
        Domain.Enums.Position.Goalkeeper => "Gardien", Domain.Enums.Position.CentreBack => "Défenseur central",
        Domain.Enums.Position.FullBack => "Latéral", Domain.Enums.Position.DefensiveMid => "Milieu défensif",
        Domain.Enums.Position.CentralMid => "Milieu central", Domain.Enums.Position.AttackingMid => "Milieu offensif",
        Domain.Enums.Position.Winger => "Ailier", _ => "Attaquant"
    };

    public static string PositionPlural(Position p) => p switch
    {
        Domain.Enums.Position.Goalkeeper => "gardiens", Domain.Enums.Position.CentreBack => "défenseurs centraux",
        Domain.Enums.Position.FullBack => "latéraux", Domain.Enums.Position.DefensiveMid => "milieux défensifs",
        Domain.Enums.Position.CentralMid => "milieux centraux", Domain.Enums.Position.AttackingMid => "milieux offensifs",
        Domain.Enums.Position.Winger => "ailiers", _ => "attaquants"
    };

    public static string Profile(PlayerProfile p) => p switch
    {
        PlayerProfile.Gem => "Pépite", PlayerProfile.ConfirmedElite => "Élite confirmé",
        PlayerProfile.RisingProspect => "Jeune à suivre", PlayerProfile.ReliableStarter => "Titulaire fiable",
        PlayerProfile.RotationPlayer => "Joueur de rotation", _ => "Profil limité"
    };

    public static string Recommendation(Recommendation r) => r switch
    {
        Domain.Enums.Recommendation.Recruit => "Recruter", Domain.Enums.Recommendation.FollowClosely => "Suivre de près",
        Domain.Enums.Recommendation.Observe => "Observer", Domain.Enums.Recommendation.Discard => "Écarter",
        _ => "Compléter les données"
    };

    public static string RoleLabel(UserRole role) => role switch
    {
        UserRole.Admin => "Administrateur",
        UserRole.President => "Président",
        UserRole.VicePresident => "Vice-président",
        UserRole.HeadCoach => "Entraîneur principal",
        UserRole.GoalkeeperCoach => "Entraîneur des gardiens",
        UserRole.DefenderCoach => "Entraîneur des défenseurs",
        UserRole.MidfieldCoach => "Entraîneur du milieu",
        UserRole.AttackerCoach => "Entraîneur des attaquants",
        UserRole.FitnessCoach => "Préparateur physique",
        UserRole.Doctor => "Médecin",
        UserRole.Scout => "Recruteur",
        UserRole.Analyst => "Analyste",
        UserRole.Player => "Joueur",
        _ => role.ToString()
    };
}
