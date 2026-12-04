using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public record TopTalentRow(Guid Id, string Initials, string FullName, string Subtitle, string ProfileText,
    BadgeKind ProfileKind, double Score, string ScoreText);

public record AlertRow(Guid PlayerId, string Message, AlertKind Kind, bool IsUrgent);

public partial class DashboardViewModel : ViewModelBase
{
    private readonly IDashboardService _service;
    private readonly INavigationService _nav;
    private readonly IAlertService _alerts;
    private readonly ISessionService _session;

    public DashboardViewModel(IDashboardService service, INavigationService nav, IAlertService alerts, ISessionService session)
    {
        _service = service;
        _nav = nav;
        _alerts = alerts;
        _session = session;
        Title = "Tableau de bord";
        _session.Changed += (_, _) => Greeting = BuildGreeting();
    }

    [ObservableProperty] private string _greeting = "";

    [ObservableProperty] private int _playersTracked;
    [ObservableProperty] private int _talentsDetected;
    [ObservableProperty] private int _activeInjuries;
    [ObservableProperty] private int _highRiskPlayers;
    [ObservableProperty] private int _expiringContracts;
    [ObservableProperty] private int _openGoals;
    [ObservableProperty] private double _averageScore;
    [ObservableProperty] private string _averageScoreText = "0.0";

    // Proprietes de compatibilite avec la vue existante
    [ObservableProperty] private string _averageLabel = "—";
    [ObservableProperty] private BadgeKind _averageKind = BadgeKind.Neutral;
    [ObservableProperty] private string _averageHint = "";
    [ObservableProperty] private string _talentsText = "0";
    [ObservableProperty] private string _trackedText = "0";
    [ObservableProperty] private string _injuriesText = "0";
    [ObservableProperty] private string _highRiskText = "0";
    [ObservableProperty] private string _actionsText = "0";
    [ObservableProperty] private string _actionsSubtitle = "";
    public bool HasNoAlerts => Alerts.Count == 0;

    // Visibilite des cartes selon le role
    [ObservableProperty] private bool _showPlayersKpi = true;
    [ObservableProperty] private bool _showTalentsKpi = true;
    [ObservableProperty] private bool _showMedicalKpi = true;
    [ObservableProperty] private bool _showContractsKpi = true;
    [ObservableProperty] private bool _showTopTalents = true;
    [ObservableProperty] private bool _showAlerts = true;
    [ObservableProperty] private bool _showTrend = true;
    [ObservableProperty] private string _dashboardSubtitle = "Vue d'ensemble de votre vivier de joueurs.";

    public ObservableCollection<TopTalentRow> TopTalents { get; } = new();
    public ObservableCollection<AlertRow> Alerts { get; } = new();
    public ObservableCollection<TrendPoint> ScoreTrend { get; } = new();

    public override Task InitializeAsync(object? parameter) => LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            Greeting = BuildGreeting();
            ApplyRoleVisibility();
            var s = await _service.GetSummaryAsync();

            PlayersTracked = s.PlayersTracked;
            TalentsDetected = s.TalentsDetected;
            ActiveInjuries = s.ActiveInjuries;
            HighRiskPlayers = s.HighRiskPlayers;
            ExpiringContracts = s.ExpiringContracts;
            OpenGoals = s.OpenGoals;
            AverageScore = s.AverageTalentScore;
            AverageScoreText = s.AverageTalentScore.ToString("0.0", Labels.Culture);

            TalentsText = TalentsDetected.ToString();
            TrackedText = PlayersTracked.ToString();
            InjuriesText = ActiveInjuries.ToString();
            HighRiskText = HighRiskPlayers.ToString();
            ActionsText = (ExpiringContracts + OpenGoals).ToString();
            ActionsSubtitle = $"{ExpiringContracts} contrat(s) à renouveler · {OpenGoals} objectif(s) ouvert(s)";
            (AverageLabel, AverageKind) = AverageScore switch
            {
                >= 80 => ("Excellent", BadgeKind.Success),
                >= 65 => ("Bon", BadgeKind.Info),
                >= 50 => ("Moyen", BadgeKind.Warning),
                _ => ("À renforcer", BadgeKind.Danger)
            };
            AverageHint = $"Basé sur {PlayersTracked} joueur(s) suivi(s).";

            TopTalents.Clear();
            foreach (var t in s.TopTalents)
                TopTalents.Add(new TopTalentRow(t.PlayerId, Mappers.Initials(t.FullName), t.FullName,
                    $"{Labels.Position(t.Position)} · {t.Age} ans", Mappers.ProfileText(t.Profile),
                    Mappers.ProfileKind(t.Profile), t.Score, t.Score.ToString("0.0", Labels.Culture)));

            Alerts.Clear();
            foreach (var a in s.Alerts)
                Alerts.Add(new AlertRow(a.PlayerId, a.Message, a.Kind, a.IsUrgent));
            _alerts.Set(s.Alerts.Count);
            OnPropertyChanged(nameof(HasNoAlerts));

            ScoreTrend.Clear();
            foreach (var p in s.ScoreTrend)
                ScoreTrend.Add(new TrendPoint(p.Date.ToString("MM/yy", Labels.Culture), p.Value));
        }
        finally { IsBusy = false; }
    }

    private void ApplyRoleVisibility()
    {
        var role = _session.CurrentUser?.Role ?? UserRole.Scout;
        var ctx = _session as ICurrentUserContext;
        var canMedical = ctx?.Can(Permission.ViewMedical) ?? false;
        var canContracts = ctx?.Can(Permission.ViewContractsFinance) ?? false;
        var canAllPlayers = ctx?.Can(Permission.ViewAllPlayers) ?? false;

        ShowPlayersKpi = role != UserRole.Player;
        ShowTalentsKpi = role is not UserRole.Doctor;
        ShowMedicalKpi = canMedical;
        ShowContractsKpi = canContracts;
        ShowTopTalents = role is not UserRole.Doctor and not UserRole.Player;
        ShowAlerts = true;
        ShowTrend = role is not UserRole.Doctor;

        DashboardSubtitle = role switch
        {
            UserRole.HeadCoach or UserRole.Admin => "Vue d'ensemble de votre vivier de joueurs.",
            UserRole.President or UserRole.VicePresident => "Indicateurs clés du club et points de vigilance.",
            UserRole.GoalkeeperCoach or UserRole.DefenderCoach or UserRole.MidfieldCoach or UserRole.AttackerCoach
                => "Joueurs de votre secteur, progression et points à améliorer.",
            UserRole.FitnessCoach => "Condition physique, charge récente et joueurs à risque.",
            UserRole.Doctor => "Blessures actives, retours prévus et risque par joueur.",
            UserRole.Scout => "Cibles, shortlists et classement de détection.",
            UserRole.Analyst => "Analyses, comparaisons et indicateurs de suivi.",
            UserRole.Player => "Votre espace personnel.",
            _ => "Vue d'ensemble."
        };

        // Ajustements plus fins par role
        if (role == UserRole.FitnessCoach)
        {
            ShowTalentsKpi = false;
            ShowContractsKpi = false;
            ShowTopTalents = true;
        }
        else if (role == UserRole.Doctor)
        {
            ShowPlayersKpi = true;
            ShowContractsKpi = false;
            ShowTalentsKpi = false;
            ShowTopTalents = false;
        }
        else if (role is UserRole.Scout or UserRole.Analyst)
        {
            ShowMedicalKpi = false;
            ShowContractsKpi = false;
        }
        else if (role is UserRole.President or UserRole.VicePresident)
        {
            ShowMedicalKpi = true;
            ShowContractsKpi = true;
        }
    }

    [RelayCommand] private void OpenPlayer(Guid id) => _nav.NavigateTo<PlayerProfileViewModel>(id);

    private string BuildGreeting()
    {
        var hour = DateTime.Now.Hour;
        string part = hour < 12 ? "Bonjour" : hour < 18 ? "Bon apr��s-midi" : "Bonsoir";
        var name = _session.CurrentUser?.DisplayName ?? "";
        var first = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? name;
        return $"{part}, {first}";
    }
}
