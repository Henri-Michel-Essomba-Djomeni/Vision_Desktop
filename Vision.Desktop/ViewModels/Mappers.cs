using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Correspondances entre le domaine et l'affichage
public static class Mappers
{
    public static BadgeKind ProfileKind(PlayerProfile p) => p switch
    {
        PlayerProfile.Gem => BadgeKind.Success,
        PlayerProfile.ConfirmedElite => BadgeKind.Info,
        PlayerProfile.RisingProspect => BadgeKind.Info,
        PlayerProfile.ReliableStarter => BadgeKind.Neutral,
        PlayerProfile.RotationPlayer => BadgeKind.Warning,
        _ => BadgeKind.Danger
    };

    public static string Initials(string fullName) =>
        string.Concat(fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));

    public static string ProfileText(PlayerProfile p) => Labels.Profile(p);
}
