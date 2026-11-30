using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Domain.Entities;

namespace Vision.Desktop.ViewModels;

public partial class MatchEntryViewModel : ViewModelBase
{
    private readonly IMatchStatService _matches;
    private readonly IPlayerService _players;

    public MatchEntryViewModel(IMatchStatService matches, IPlayerService players)
    {
        _matches = matches;
        _players = players;
    }

    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private Option<Guid>? _playerOption;
    [ObservableProperty] private DateTime _date = DateTime.Today;
    [ObservableProperty] private string _opponent = "";
    [ObservableProperty] private string _competition = "";
    [ObservableProperty] private int _minutesPlayed = 90;
    [ObservableProperty] private int _goals;
    [ObservableProperty] private int _assists;
    [ObservableProperty] private int _shots;
    [ObservableProperty] private int _shotsOnTarget;
    [ObservableProperty] private int _keyPasses;
    [ObservableProperty] private int _passesAttempted;
    [ObservableProperty] private int _passesCompleted;
    [ObservableProperty] private int _dribblesAttempted;
    [ObservableProperty] private int _dribblesWon;
    [ObservableProperty] private int _tacklesWon;
    [ObservableProperty] private int _interceptions;
    [ObservableProperty] private int _saves;
    [ObservableProperty] private int _goalsConceded;
    [ObservableProperty] private int _yellowCards;
    [ObservableProperty] private int _redCards;
    [ObservableProperty] private double _rating = 6.5;

    public ObservableCollection<Option<Guid>> Players { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        Title = "Ajouter un match";
        var list = await _players.GetListAsync(new PlayerFilter());
        Players.Clear();
        foreach (var p in list) Players.Add(new Option<Guid>(p.FullName, p.Id));
        if (parameter is Guid id) PlayerOption = Players.FirstOrDefault(o => o.Value == id) ?? Players.FirstOrDefault();
        else PlayerOption = Players.FirstOrDefault();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var errors = new List<string>();
        if (PlayerOption == null) errors.Add("Choisissez un joueur.");
        if (string.IsNullOrWhiteSpace(Opponent)) errors.Add("L'adversaire est obligatoire.");
        if (MinutesPlayed is < 0 or > 130) errors.Add("Les minutes doivent être comprise entre 0 et 130.");
        if (Rating is < 0 or > 10) errors.Add("La note doit être comprise entre 0 et 10.");
        if (PassesCompleted > PassesAttempted) errors.Add("Les passes réussies ne peuvent pas dépasser les passes tentées.");
        if (DribblesWon > DribblesAttempted) errors.Add("Les dribbles réussis ne peuvent pas dépasser les dribbles tentés.");
        if (ShotsOnTarget > Shots) errors.Add("Les tirs cadrés ne peuvent pas dépasser les tirs.");
        if (errors.Count > 0) { ErrorText = string.Join("\n", errors); return; }

        var stat = new MatchStat
        {
            PlayerId = PlayerOption!.Value,
            Date = Date.Date,
            Opponent = Opponent.Trim(),
            Competition = Competition.Trim(),
            MinutesPlayed = MinutesPlayed, Goals = Goals, Assists = Assists, Shots = Shots,
            ShotsOnTarget = ShotsOnTarget, KeyPasses = KeyPasses,
            PassesAttempted = PassesAttempted, PassesCompleted = PassesCompleted,
            DribblesAttempted = DribblesAttempted, DribblesWon = DribblesWon,
            TacklesWon = TacklesWon, Interceptions = Interceptions, Saves = Saves,
            GoalsConceded = GoalsConceded, YellowCards = YellowCards, RedCards = RedCards,
            Rating = Rating
        };
        try
        {
            await _matches.AddAsync(stat);
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}
