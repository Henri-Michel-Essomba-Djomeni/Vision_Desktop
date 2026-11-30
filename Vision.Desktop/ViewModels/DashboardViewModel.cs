using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;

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
    }

    [ObservableProperty] private string _greeting = "";
    [ObservableProperty] private double _averageScore;
    [ObservableProperty] private string _averageLabel = "";
    [ObservableProperty] private BadgeKind _averageKind = BadgeKind.Neutral;
    [ObservableProperty] private string _averageHint = "";
    [ObservableProperty] private string _talentsText = "0";
    [ObservableProperty] private string _trackedText = "0";
    [ObservableProperty] private string _injuriesText = "0";
    [ObservableProperty] private string _highRiskText = "0";
    [ObservableProperty] private string _actionsText = "0";
    [ObservableProperty] private string _actionsSubtitle = "";
    [ObservableProperty] private IReadOnlyList<TrendPoint> _trend = Array.Empty<TrendPoint>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNoAlerts))] private bool _hasAlerts;

    public bool HasNoAlerts => !HasAlerts;
    public ObservableCollection<TopTalentRow> TopTalents { get; } = new();
    public ObservableCollection<AlertRow> Alerts { get; } = new();

    public override Task InitializeAsync(object? parameter) => LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var s = await _service.GetSummaryAsync();
            var first = _session.CurrentUser?.DisplayName.Split(' ').FirstOrDefault() ?? "";
            Greeting = $"Bonjour {first}, voici le point sur votre vivier.";

            AverageScore = s.AverageTalentScore;
            (AverageLabel, AverageKind, AverageHint) = s.AverageTalentScore switch
            {
                >= 75 => ("Très bon", BadgeKind.Success, "Vivier de très haut niveau : plusieurs profils sont prêts à être recrutés."),
                >= 65 => ("Bon", BadgeKind.Success, "Bon niveau général, avec des profils intéressants à suivre."),
                >= 50 => ("Moyen", BadgeKind.Warning, "Niveau moyen : le vivier gagnerait à être renforcé sur certains postes."),
                _ => ("Faible", BadgeKind.Danger, "Vivier à renforcer : peu de profils atteignent le niveau attendu.")
            };

            TalentsText = s.TalentsDetected.ToString();
            TrackedText = s.PlayersTracked.ToString();
            InjuriesText = s.ActiveInjuries.ToString();
            HighRiskText = s.HighRiskPlayers.ToString();
            ActionsText = (s.ExpiringContracts + s.OpenGoals).ToString();
            ActionsSubtitle = $"{s.ExpiringContracts} contrat(s) à renouveler, {s.OpenGoals} objectif(s) en cours";

            Trend = s.ScoreTrend.Select(p => new TrendPoint(p.Date.ToString("MMM", Labels.Culture), p.Value)).ToList();

            TopTalents.Clear();
            foreach (var t in s.TopTalents)
                TopTalents.Add(new TopTalentRow(t.PlayerId, Mappers.Initials(t.FullName), t.FullName,
                    $"{Labels.Position(t.Position)} · {t.Age} ans", Mappers.ProfileText(t.Profile),
                    Mappers.ProfileKind(t.Profile), t.Score, Math.Round(t.Score).ToString("0")));

            Alerts.Clear();
            foreach (var a in s.Alerts) Alerts.Add(new AlertRow(a.PlayerId, a.Message, a.Kind, a.IsUrgent));
            HasAlerts = Alerts.Count > 0;
            _alerts.Set(Alerts.Count);
        }
        finally { IsBusy = false; }
    }

    // La fiche joueur remplacera cet ecran temporaire en phase 5
    [RelayCommand]
    private void OpenPlayer(Guid id) => _nav.NavigateTo<PlaceholderViewModel>("Fiche joueur");
}
