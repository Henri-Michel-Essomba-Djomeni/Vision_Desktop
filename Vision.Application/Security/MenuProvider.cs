using Vision.Domain.Enums;

namespace Vision.Application.Security;

// Menu adapte au role/permissions (logique pure, testable)
public static class MenuProvider
{
    public static IReadOnlyList<MenuItemDefinition> GetMenu(UserRole role, IPermissionService permissions)
    {
        if (role == UserRole.Player)
        {
            return
            [
                new("my-space", "Mon espace", "Icon.Dashboard"),
                new("my-matches", "Mes matchs", "Icon.Matches"),
                new("my-goals", "Mes objectifs", "Icon.Career")
            ];
        }

        var items = new List<MenuItemDefinition>
        {
            new("dashboard", "Tableau de bord", "Icon.Dashboard"),
            new("players", "Joueurs", "Icon.Players", Permission.ViewAllPlayers),
            new("talents", "Détection de talents", "Icon.Target", Permission.ViewAllPlayers),
            new("compare", "Comparateur", "Icon.Compare", Permission.ViewAllPlayers),
            new("career", "Carrière", "Icon.Career", Permission.ViewAllPlayers),
            new("medical", "Médical", "Icon.Medical", Permission.ViewMedical),
            new("matches", "Matchs", "Icon.Matches", Permission.ViewAllPlayers),
            new("shortlists", "Shortlists", "Icon.Shortlist", Permission.ViewAllPlayers),
            new("send-notifications", "Envoyer une notification", "Icon.Bell", Permission.SendNotifications),
            new("reports", "Rapports", "Icon.Reports", Permission.ViewAllPlayers),
            new("videos", "Vidéos", "Icon.Video", Permission.UploadVideos),
            new("tactics", "Tactique", "Icon.Target", Permission.ManageTactics),
            new("assistant", "Assistant IA", "Icon.Assistant"),
            new("publications", "Publications", "Icon.Reports", Permission.PublishSocial),
            new("polls", "Sondages", "Icon.Reports", Permission.Vote),
            new("users", "Utilisateurs", "Icon.Users", Permission.ManageUsers),
            new("settings", "Paramètres", "Icon.Settings", Permission.ManageUsers)
        };

        return items
            .Where(i => i.RequiredPermission is null || permissions.Can(role, i.RequiredPermission.Value))
            .Where(i => i.Key != "assistant" || role is UserRole.Admin or UserRole.President
                or UserRole.VicePresident or UserRole.HeadCoach or UserRole.GoalkeeperCoach
                or UserRole.DefenderCoach or UserRole.MidfieldCoach or UserRole.AttackerCoach
                or UserRole.FitnessCoach or UserRole.Doctor or UserRole.Analyst or UserRole.Scout)
            .Where(i => i.Key != "medical" || role is UserRole.Admin or UserRole.President or UserRole.VicePresident
                or UserRole.HeadCoach or UserRole.FitnessCoach or UserRole.Doctor)
            .ToList();
    }
}
