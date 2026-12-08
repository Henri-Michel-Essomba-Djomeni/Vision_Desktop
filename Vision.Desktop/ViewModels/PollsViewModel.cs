using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

// Ligne de saisie d'un choix de sondage (vide par defaut)
public partial class OptionDraftRow : ObservableObject
{
    [ObservableProperty] private string _text = "";
}

// Resultat affiche d'un choix, avec mention du vote du connecte
public sealed record PollResultRow(string Label, int Votes, double Percent, bool IsMine);

// Sondage affiche cote staff : question, vote, barres de resultats et consensus
public partial class PollRow : ObservableObject
{
    private readonly Func<Guid, Task> _vote;
    private readonly Func<Task> _close;
    private readonly Func<Task> _delete;
    private readonly Guid _pollId;

    public PollRow(PollInfo info, Func<Guid, Task> vote, Func<Task> close, Func<Task> delete)
    {
        _pollId = info.Id;
        _vote = vote;
        _close = close;
        _delete = delete;
        Question = info.Question;
        MetaText = BuildMeta(info);
        ConsensusText = info.ConsensusText;
        IsOpen = info.IsOpen;
        Results = info.Results
            .Select(r => new PollResultRow(r.Label, r.Votes, r.Percent, r.OptionId == info.MyVoteOptionId))
            .ToList();
        Options = info.Options;
        CanVote = info.IsOpen && info.MyVoteOptionId == null;
        MyVoteText = info.MyVoteOptionId.HasValue
            ? $"Votre vote : {info.Options.FirstOrDefault(o => o.Id == info.MyVoteOptionId)?.Label ?? ""}"
            : "";
    }

    public string Question { get; }
    public string MetaText { get; }
    public string ConsensusText { get; }
    public bool IsOpen { get; }
    public bool CanVote { get; }
    public string MyVoteText { get; }
    public IReadOnlyList<PollOptionInfo> Options { get; }
    public IReadOnlyList<PollResultRow> Results { get; }

    [RelayCommand]
    private async Task VoteAsync(Guid optionId) => await _vote(optionId);

    [RelayCommand]
    private async Task CloseAsync() => await _close();

    [RelayCommand]
    private async Task DeleteAsync() => await _delete();

    private static string BuildMeta(PollInfo info)
    {
        var meta = $"{info.PlayerName} · créé le {info.CreatedAt:dd/MM/yyyy}";
        if (info.ClosesAt.HasValue) meta += $" · clôture le {info.ClosesAt.Value:dd/MM/yyyy}";
        meta += info.IsOpen ? " · en cours" : " · clos";
        if (info.IsAnonymous) meta += " · anonyme";
        if (info.VisibleToPlayer) meta += " · visible joueur";
        return meta;
    }
}

// Ecran Sondages : creation reservee aux roles CreatePolls dans leur portee,
// vote pour les roles autorises, resultats agreges sans votants identifies
public partial class PollsViewModel : ViewModelBase
{
    private readonly IPollService _polls;
    private readonly IPlayerService _players;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private IReadOnlyList<PlayerListItem> _playerOptions = Array.Empty<PlayerListItem>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSelectedPlayer))] private PlayerListItem? _selectedPlayer;
    [ObservableProperty] private bool _canCreatePolls;
    [ObservableProperty] private string _questionText = "";
    public ObservableCollection<OptionDraftRow> OptionDrafts { get; } = [new(), new()];
    [ObservableProperty] private DateTime? _closesAt;
    [ObservableProperty] private bool _pollVisibleToPlayer;
    [ObservableProperty] private bool _pollAnonymous;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _hasPolls;

    public bool HasSelectedPlayer => SelectedPlayer != null;
    public ObservableCollection<PollRow> PollRows { get; } = new();

    public PollsViewModel(IPollService polls, IPlayerService players, IDialogService dialogs,
        ISessionService session)
    {
        _polls = polls;
        _players = players;
        _dialogs = dialogs;
        CanCreatePolls = session is ICurrentUserContext ctx && ctx.Can(Permission.CreatePolls);
        Title = "Sondages";
    }

    public override async Task InitializeAsync(object? parameter) => await LoadPlayersAsync();

    private async Task LoadPlayersAsync()
    {
        try
        {
            IsBusy = true;
            PlayerOptions = await _players.GetListAsync(new PlayerFilter
            {
                SortBy = PlayerSortBy.Name,
                Descending = false
            });
            SelectedPlayer = PlayerOptions.FirstOrDefault();
        }
        catch (Exception ex) { StatusMessage = ex.Message; }
        finally { IsBusy = false; }
    }

    partial void OnSelectedPlayerChanged(PlayerListItem? value) => _ = LoadPollsAsync();

    private async Task LoadPollsAsync()
    {
        PollRows.Clear();
        HasPolls = false;
        if (SelectedPlayer == null) return;
        try
        {
            foreach (var info in await _polls.GetForPlayerAsync(SelectedPlayer.Id))
            {
                PollRows.Add(new PollRow(info,
                    optionId => VoteAsync(info.Id, optionId),
                    () => ClosePollAsync(info.Id),
                    () => DeletePollAsync(info.Id)));
            }
            HasPolls = PollRows.Count > 0;
        }
        catch (Exception ex) { StatusMessage = ex.Message; }
    }

    [RelayCommand]
    private void AddOption()
    {
        if (OptionDrafts.Count < 6) OptionDrafts.Add(new OptionDraftRow());
    }

    [RelayCommand]
    private void RemoveOption(OptionDraftRow? row)
    {
        if (row != null && OptionDrafts.Count > 2) OptionDrafts.Remove(row);
    }

    [RelayCommand]
    private async Task CreatePollAsync()
    {
        if (SelectedPlayer == null)
        {
            _dialogs.ShowMessage("Sondages", "Sélectionnez d'abord le joueur concerné.");
            return;
        }

        try
        {
            var request = new PollCreateRequest(
                SelectedPlayer.Id,
                QuestionText,
                OptionDrafts.Select(o => o.Text).ToList(),
                // La date choisie couvre toute la journee
                ClosesAt?.Date.AddDays(1),
                PollVisibleToPlayer,
                PollAnonymous);
            await _polls.CreateAsync(request);
            QuestionText = "";
            OptionDrafts.Clear();
            OptionDrafts.Add(new OptionDraftRow());
            OptionDrafts.Add(new OptionDraftRow());
            ClosesAt = null;
            PollVisibleToPlayer = false;
            PollAnonymous = false;
            StatusMessage = "Sondage créé.";
            await LoadPollsAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Sondages", ex.Message);
        }
    }

    private async Task VoteAsync(Guid pollId, Guid optionId)
    {
        try
        {
            await _polls.VoteAsync(pollId, optionId);
            await LoadPollsAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Sondages", ex.Message);
        }
    }

    private async Task ClosePollAsync(Guid pollId)
    {
        try
        {
            await _polls.CloseAsync(pollId);
            await LoadPollsAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Sondages", ex.Message);
        }
    }

    private async Task DeletePollAsync(Guid pollId)
    {
        if (!_dialogs.Confirm("Supprimer ce sondage et ses votes ?")) return;
        try
        {
            await _polls.DeleteAsync(pollId);
            await LoadPollsAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Sondages", ex.Message);
        }
    }
}
