using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Services;
using Vision.Domain.Entities;

namespace Vision.Desktop.ViewModels;

public record MatchRow(Guid Id, Guid PlayerId, string PlayerName, string DateText, string Opponent,
    string Competition, string MinutesText, string GoalsText, string AssistsText, string RatingText);

public partial class MatchesViewModel : ViewModelBase
{
    private readonly IMatchStatService _matches;
    private readonly IPlayerService _players;
    private readonly IDialogService _dialogs;
    private readonly INavigationService _nav;

    public MatchesViewModel(IMatchStatService matches, IPlayerService players, IDialogService dialogs,
        INavigationService nav)
    {
        _matches = matches;
        _players = players;
        _dialogs = dialogs;
        _nav = nav;
        Title = "Matchs";
    }

    [ObservableProperty] private Option<Guid?>? _playerOption;
    [ObservableProperty] private DateTime? _fromDate;
    [ObservableProperty] private DateTime? _toDate;
    [ObservableProperty] private string _countText = "";

    public ObservableCollection<Option<Guid?>> Players { get; } = new();
    public ObservableCollection<MatchRow> Rows { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        var list = await _players.GetListAsync(new PlayerFilter());
        Players.Clear();
        Players.Add(new Option<Guid?>("Tous les joueurs", null));
        foreach (var p in list) Players.Add(new Option<Guid?>(p.FullName, p.Id));
        PlayerOption = Players[0];
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var all = await _matches.GetAllAsync(FromDate, ToDate);
        var names = (await _players.GetListAsync(new PlayerFilter())).ToDictionary(p => p.Id, p => p.FullName);
        var filtered = PlayerOption?.Value == null ? all : all.Where(m => m.PlayerId == PlayerOption.Value);

        Rows.Clear();
        var culture = Labels.Culture;
        foreach (var m in filtered)
        {
            Rows.Add(new MatchRow(m.Id, m.PlayerId,
                names.GetValueOrDefault(m.PlayerId, m.Player?.FullName ?? "Joueur"),
                m.Date.ToString("dd/MM/yyyy", culture), m.Opponent, m.Competition,
                $"{m.MinutesPlayed} min", m.Goals.ToString(), m.Assists.ToString(),
                m.Rating.ToString("0.0", culture)));
        }
        CountText = $"{Rows.Count} match(s)";
    }

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
        PlayerOption = Players.FirstOrDefault();
        FromDate = null;
        ToDate = null;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AddMatchAsync()
    {
        if (await _dialogs.ShowDialogAsync<MatchEntryViewModel>(PlayerOption?.Value)) await LoadAsync();
    }

    [RelayCommand] private void OpenPlayer(Guid playerId) => _nav.NavigateTo<PlayerProfileViewModel>(playerId);
}
