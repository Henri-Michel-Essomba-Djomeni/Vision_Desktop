using Vision.Domain.Enums;

namespace Vision.Application.Security;

// Regles de permissions pures (sans base ni interface)
public sealed class PermissionService : IPermissionService
{
    private static readonly IReadOnlySet<Position> AllPositions =
        Enum.GetValues<Position>().ToHashSet();

    private static readonly IReadOnlySet<Position> GoalkeeperPositions =
        new HashSet<Position> { Position.Goalkeeper };

    private static readonly IReadOnlySet<Position> DefenderPositions =
        new HashSet<Position> { Position.CentreBack, Position.FullBack };

    private static readonly IReadOnlySet<Position> MidfieldPositions =
        new HashSet<Position> { Position.DefensiveMid, Position.CentralMid, Position.AttackingMid };

    private static readonly IReadOnlySet<Position> AttackerPositions =
        new HashSet<Position> { Position.Winger, Position.Striker };

    private static readonly IReadOnlyDictionary<UserRole, IReadOnlySet<Permission>> Matrix =
        BuildMatrix();

    public bool Can(UserRole role, Permission permission) =>
        PermissionsFor(role).Contains(permission);

    public IReadOnlySet<Permission> PermissionsFor(UserRole role) =>
        Matrix.TryGetValue(role, out var permissions)
            ? permissions
            : new HashSet<Permission>();

    public IReadOnlySet<Position> AllowedPositions(UserRole role) => role switch
    {
        UserRole.GoalkeeperCoach => GoalkeeperPositions,
        UserRole.DefenderCoach => DefenderPositions,
        UserRole.MidfieldCoach => MidfieldPositions,
        UserRole.AttackerCoach => AttackerPositions,
        UserRole.Player => new HashSet<Position>(),
        _ => AllPositions
    };

    private static IReadOnlyDictionary<UserRole, IReadOnlySet<Permission>> BuildMatrix()
    {
        var admin = AllPermissions();

        var president = Set(
            Permission.ViewAllPlayers,
            Permission.ViewMedical,
            Permission.ViewContractsFinance,
            Permission.ViewPublishedLineup,
            Permission.PublishSocial,
            Permission.SendNotifications,
            Permission.Vote);

        var headCoach = Set(
            Permission.ViewAllPlayers,
            Permission.CreateEvaluation,
            Permission.ViewMedical,
            Permission.ViewContractsFinance, // lecture, montants detailles filtres par service
            Permission.ManageTactics,
            Permission.ViewPublishedLineup,
            Permission.UploadVideos,
            Permission.RunVideoAnalysis,
            Permission.PublishSocial,
            Permission.SendNotifications,
            Permission.CreatePolls,
            Permission.Vote,
            Permission.EditPlayer);

        var goalkeeperCoach = PosteCoachPermissions();
        var defenderCoach = PosteCoachPermissions();
        var midfieldCoach = PosteCoachPermissions();
        var attackerCoach = PosteCoachPermissions();

        var fitnessCoach = Set(
            Permission.ViewAllPlayers,
            Permission.CreateEvaluation, // physique, scope service
            Permission.ViewMedical,
            Permission.ViewPublishedLineup,
            Permission.SendNotifications,
            Permission.Vote,
            Permission.EditPlayer);

        var doctor = Set(
            Permission.ViewAllPlayers, // volet medical uniquement, scope service
            Permission.ViewMedical,
            Permission.EditMedical,
            Permission.ViewPublishedLineup,
            Permission.SendNotifications, // medical, scope service
            Permission.Vote);

        var scout = Set(
            Permission.ViewAllPlayers, // joueurs suivis/cibles, scope service
            Permission.CreateEvaluation,
            Permission.ViewPublishedLineup,
            Permission.UploadVideos,
            Permission.RunVideoAnalysis,
            Permission.CreatePolls,
            Permission.Vote,
            Permission.EditPlayer);

        var analyst = Set(
            Permission.ViewAllPlayers,
            Permission.ViewPublishedLineup,
            Permission.ManageTactics, // proposition/analyse, scope service
            Permission.UploadVideos,
            Permission.RunVideoAnalysis,
            Permission.CreatePolls,
            Permission.Vote,
            Permission.EditPlayer);

        var player = Set(
            Permission.ViewMedical, // soi-meme uniquement, scope service
            Permission.ViewContractsFinance, // soi-meme uniquement, scope service
            Permission.ViewPublishedLineup);

        return new Dictionary<UserRole, IReadOnlySet<Permission>>
        {
            [UserRole.Admin] = admin,
            [UserRole.President] = president,
            [UserRole.VicePresident] = president,
            [UserRole.HeadCoach] = headCoach,
            [UserRole.GoalkeeperCoach] = goalkeeperCoach,
            [UserRole.DefenderCoach] = defenderCoach,
            [UserRole.MidfieldCoach] = midfieldCoach,
            [UserRole.AttackerCoach] = attackerCoach,
            [UserRole.FitnessCoach] = fitnessCoach,
            [UserRole.Doctor] = doctor,
            [UserRole.Scout] = scout,
            [UserRole.Analyst] = analyst,
            [UserRole.Player] = player
        };
    }

    // Permissions de base d'un coach de poste (portee limitee au secteur dans les services)
    private static IReadOnlySet<Permission> PosteCoachPermissions() => Set(
        Permission.ViewAllPlayers,
        Permission.CreateEvaluation,
        Permission.ViewMedical, // statut seul, scope service
        Permission.ManageTactics, // propose, scope service
        Permission.ViewPublishedLineup,
        Permission.UploadVideos,
        Permission.RunVideoAnalysis,
        Permission.SendNotifications, // son secteur, scope service
        Permission.CreatePolls,
        Permission.Vote,
        Permission.EditPlayer);

    private static IReadOnlySet<Permission> AllPermissions() =>
        Enum.GetValues<Permission>().ToHashSet();

    private static IReadOnlySet<Permission> Set(params Permission[] permissions) =>
        permissions.ToHashSet();
}
