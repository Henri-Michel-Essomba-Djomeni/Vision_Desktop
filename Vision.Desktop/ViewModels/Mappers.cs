using System.Windows;
using System.Windows.Media;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Table unique des couleurs semantiques (BUG-03)
public static class Mappers
{
    // Score : excellent / bon / moyen / faible
    public static BadgeKind ScoreKind(double score) => score switch
    {
        >= 80 => BadgeKind.Success,
        >= 65 => BadgeKind.Info,
        >= 50 => BadgeKind.Warning,
        _ => BadgeKind.Danger
    };

    public static string ScoreText(double score) => score switch
    {
        >= 80 => "Excellent",
        >= 65 => "Bon",
        >= 50 => "Moyen",
        _ => "Faible"
    };

    // Risque : faible = vert, modere = orange, eleve = rouge
    public static BadgeKind RiskKind(RiskLevel risk) => risk switch
    {
        RiskLevel.High => BadgeKind.Danger,
        RiskLevel.Moderate => BadgeKind.Warning,
        _ => BadgeKind.Success
    };

    public static string RiskText(RiskLevel risk) => risk switch
    {
        RiskLevel.High => "Risque élevé",
        RiskLevel.Moderate => "Risque modéré",
        _ => "Risque faible"
    };

    public static string RiskShortText(RiskLevel risk) => risk switch
    {
        RiskLevel.High => "Élevé",
        RiskLevel.Moderate => "Modéré",
        _ => "Faible"
    };

    // Confiance : >= 0,5 vert, sinon orange avec avertissement
    public static BadgeKind ConfidenceKind(double confidence) =>
        confidence >= 0.5 ? BadgeKind.Success : BadgeKind.Warning;

    public static string ConfidenceText(double confidence) =>
        $"{Math.Round(confidence * 100, 0)} %";

    public static string ConfidenceLabel(double confidence) =>
        confidence >= 0.5 ? "Confiance suffisante" : "Confiance faible — à vérifier";

    // Recommandation
    public static BadgeKind RecommendationKind(Recommendation recommendation) => recommendation switch
    {
        Recommendation.Recruit => BadgeKind.Success,
        Recommendation.FollowClosely => BadgeKind.Info,
        Recommendation.CompleteData => BadgeKind.Warning,
        Recommendation.Discard => BadgeKind.Danger,
        _ => BadgeKind.Neutral
    };

    // Profil
    public static BadgeKind ProfileKind(PlayerProfile profile) => profile switch
    {
        PlayerProfile.Gem => BadgeKind.Success,
        PlayerProfile.ConfirmedElite => BadgeKind.Info,
        PlayerProfile.RisingProspect => BadgeKind.InfoLight,
        PlayerProfile.RotationPlayer => BadgeKind.Warning,
        PlayerProfile.LimitedProfile => BadgeKind.Danger,
        _ => BadgeKind.Neutral
    };

    // Statut de contrat et gravite de blessure
    public static BadgeKind ContractKind(ContractStatus status) => status switch
    {
        ContractStatus.Expired => BadgeKind.Danger,
        ContractStatus.ExpiringSoon => BadgeKind.Warning,
        _ => BadgeKind.Success
    };

    public static BadgeKind SeverityKind(InjurySeverity severity) => severity switch
    {
        InjurySeverity.Minor => BadgeKind.Success,
        InjurySeverity.Moderate => BadgeKind.Warning,
        _ => BadgeKind.Danger
    };

    // Etats divers deja presents dans l'application
    public static BadgeKind GoalKind(GoalStatus status) => status switch
    {
        GoalStatus.Achieved => BadgeKind.Success,
        GoalStatus.Abandoned => BadgeKind.Danger,
        _ => BadgeKind.Info
    };

    // Une couleur par type d'etape de carriere
    public static BadgeKind CareerEntryKind(CareerEntryType type) => type switch
    {
        CareerEntryType.Youth => BadgeKind.InfoLight,
        CareerEntryType.Permanent => BadgeKind.Success,
        CareerEntryType.Loan => BadgeKind.Warning,
        _ => BadgeKind.Info
    };

    public static BadgeKind PlayerStatusKind(PlayerStatus status) => status switch
    {
        PlayerStatus.InSquad => BadgeKind.Success,
        PlayerStatus.Shortlisted => BadgeKind.Info,
        PlayerStatus.Archived => BadgeKind.Danger,
        _ => BadgeKind.Neutral
    };

    // Une seule source de brushes pour tous les badges, anneaux et barres
    public static Brush BrushFor(BadgeKind kind)
    {
        string key = kind switch
        {
            BadgeKind.Success => "Brush.Primary",
            BadgeKind.Info => "Brush.Accent",
            BadgeKind.InfoLight => "Brush.InfoLight",
            BadgeKind.Warning => "Brush.Warning",
            BadgeKind.Danger => "Brush.Danger",
            _ => "Brush.TextMuted"
        };
        return System.Windows.Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    // Priorite d'une notification : couleur semantique unique
    public static BadgeKind NotificationPriorityKind(NotificationPriority priority) => priority switch
    {
        NotificationPriority.Urgent => BadgeKind.Danger,
        NotificationPriority.High => BadgeKind.Warning,
        NotificationPriority.Normal => BadgeKind.Info,
        _ => BadgeKind.Neutral
    };

    // Heure relative lisible en francais
    public static string RelativeTime(DateTime date, DateTime now)
    {
        var delta = now - date;
        if (delta < TimeSpan.Zero) delta = TimeSpan.Zero;
        if (delta.TotalMinutes < 1) return "à l'instant";
        if (delta.TotalMinutes < 60) return $"il y a {(int)delta.TotalMinutes} min";
        if (delta.TotalHours < 24) return $"il y a {(int)delta.TotalHours} h";
        if (delta.TotalDays < 7) return $"il y a {(int)delta.TotalDays} j";
        return date.ToString("dd/MM/yyyy", Labels.Culture);
    }

    public static string Initials(string fullName) =>
        string.Concat(fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));

    public static string ProfileText(PlayerProfile profile) => Labels.Profile(profile);

    // Marqueurs video : libelle affiche et couleur semantique (actions positives vertes)
    public static string MarkerText(VideoMarkerType type) => type switch
    {
        VideoMarkerType.Dribble => "Dribble",
        VideoMarkerType.Pass => "Passe",
        VideoMarkerType.Shot => "Tir",
        VideoMarkerType.Defense => "Défense",
        VideoMarkerType.Goal => "But",
        VideoMarkerType.Mistake => "Erreur",
        _ => "Note"
    };

    public static BadgeKind MarkerKind(VideoMarkerType type) => type switch
    {
        VideoMarkerType.Mistake => BadgeKind.Danger,
        VideoMarkerType.Note => BadgeKind.Info,
        VideoMarkerType.Goal => BadgeKind.Success,
        _ => BadgeKind.Success
    };

    // Duree ou position affichee en mm:ss (arrondi a la seconde)
    public static string FormatDuration(double seconds)
    {
        var total = (int)Math.Round(Math.Max(0, seconds));
        return $"{total / 60:00}:{total % 60:00}";
    }

    // Couleur d'un message selon son niveau : un etat neutre n'est jamais rouge
    public static Brush MessageBrush(MessageLevel level) => level switch
    {
        MessageLevel.Success => BrushOf("Brush.Success"),
        MessageLevel.Warning => BrushOf("Brush.Warning"),
        MessageLevel.Error => BrushOf("Brush.Danger"),
        _ => BrushOf("Brush.InfoLight")
    };

    private static Brush BrushOf(string key) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
}

// Niveau d'un message d'interface (info neutre, succes, avertissement, erreur)
public enum MessageLevel { Info, Success, Warning, Error }
