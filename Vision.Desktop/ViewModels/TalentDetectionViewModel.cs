using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public record TalentResultRow(int Rank, Guid PlayerId, string Initials, string FullName, string AgeText,
    string PositionText, double TalentScore, string ProfileText, BadgeKind ProfileKind, string Archetype,
    string RecommendationText, string JustificationText, string RiskText);

public partial class TalentDetectionViewModel : ViewModelBase
{
    private readonly ITalentDetectionService _detection;
    private readonly IShortlistService _shortlists;
    private readonly INavigationService _nav;
    private readonly IDialogService _dialogs;

    public TalentDetectionViewModel(ITalentDetectionService detection, IShortlistService shortlists,
        INavigationService nav, IDialogService dialogs)
    {
        _detection = detection;
        _shortlists = shortlists;
        _nav = nav;
        _dialogs = dialogs;
        Title = "Détection de talents";
    }

    [ObservableProperty] private Option<Position?>? _selectedPosition;
    [ObservableProperty] private int _maxAge = 40;
    [ObservableProperty] private int _minTalentScore;
    [ObservableProperty] private bool _onlyHighPotential;
    [ObservableProperty] private bool _excludeHighInjuryRisk = true;
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Position?>> Positions { get; } = new();
    public ObservableCollection<TalentResultRow> Results { get; } = new();

    public override Task InitializeAsync(object? parameter)
    {
        Positions.Clear();
        Positions.Add(new Option<Position?>("Tous les postes", null));
        foreach (var p in Enum.GetValues<Position>()) Positions.Add(new Option<Position?>(Labels.Position(p), p));
        SelectedPosition = Positions[0];
        return RunAsync();
    }

    [RelayCommand]
    private async Task RunAsync()
    {
        var criteria = new TalentSearchCriteria
        {
            Position = SelectedPosition?.Value,
            MaxAge = MaxAge,
            MinTalentScore = MinTalentScore,
            OnlyHighPotential = OnlyHighPotential,
            ExcludeHighInjuryRisk = ExcludeHighInjuryRisk
        };
        try
        {
            var rankings = await _detection.SearchAsync(criteria);
            Results.Clear();
            foreach (var r in rankings)
            {
                var s = r.Score;
                var justification = string.Join(" ", s.Justification.Take(2).Select(j => j.Text));
                var risk = s.RiskLevel switch
                {
                    RiskLevel.High => "Risque élevé",
                    RiskLevel.Moderate => "Risque modéré",
                    _ => "Risque faible"
                };
                Results.Add(new TalentResultRow(r.Rank, r.Player.Id, Mappers.Initials(r.Player.FullName),
                    r.Player.FullName, $"{r.Player.Age(DateTime.Today)} ans", Labels.Position(r.Player.PrimaryPosition),
                    s.TalentScore, Labels.Profile(s.Profile), Mappers.ProfileKind(s.Profile), s.Archetype,
                    Labels.Recommendation(s.Recommendation), justification, risk));
            }
            CountText = $"{Results.Count} joueur(s) correspondant aux critères";
            ErrorText = "";
        }
        catch (Exception ex) { ErrorText = "Détection impossible : " + ex.Message; }
    }

    [RelayCommand] private void OpenPlayer(Guid playerId) => _nav.NavigateTo<PlayerProfileViewModel>(playerId);

    [RelayCommand]
    private async Task AddToShortlistAsync(Guid playerId)
    {
        var lists = await _shortlists.GetAllAsync();
        var target = lists.FirstOrDefault(s => s.Name == "Détection talents")
                     ?? await _shortlists.CreateAsync("Détection talents");
        await _shortlists.AddPlayerAsync(target.Id, playerId, "Repéré par la détection de talents");
        _dialogs.ShowMessage("Shortlist", "Joueur ajouté à la shortlist « Détection talents ».");
    }
}
