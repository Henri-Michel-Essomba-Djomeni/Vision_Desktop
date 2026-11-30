using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;

namespace Vision.Desktop.ViewModels;

public record ShortlistParameter(Guid? Id = null);

public partial class ShortlistDialogViewModel : ViewModelBase
{
    private readonly IShortlistService _shortlists;
    private Guid? _id;

    public ShortlistDialogViewModel(IShortlistService shortlists)
    {
        _shortlists = shortlists;
        Title = "Nouvelle shortlist";
    }

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _errorText = "";

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is not ShortlistParameter p || p.Id == null) return;
        var list = await _shortlists.GetAllAsync();
        var shortlist = list.FirstOrDefault(s => s.Id == p.Id.Value);
        if (shortlist == null) return;
        _id = shortlist.Id;
        Name = shortlist.Name;
        Title = "Renommer la shortlist";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Name)) { ErrorText = "Le nom est obligatoire."; return; }
        try
        {
            if (_id == null) await _shortlists.CreateAsync(Name.Trim());
            else await _shortlists.RenameAsync(_id.Value, Name.Trim());
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}

public partial class ShortlistPlayerDialogViewModel : ViewModelBase
{
    private readonly IShortlistService _shortlists;
    private readonly IPlayerService _players;
    private Guid _shortlistId;

    public ShortlistPlayerDialogViewModel(IShortlistService shortlists, IPlayerService players)
    {
        _shortlists = shortlists; _players = players;
        Title = "Ajouter un joueur";
    }

    [ObservableProperty] private Option<Guid>? _playerOption;
    [ObservableProperty] private string _reason = "";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Guid>> Players { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is Guid id) _shortlistId = id;
        var list = await _players.GetListAsync(new PlayerFilter());
        Players.Clear();
        foreach (var p in list) Players.Add(new Option<Guid>(p.FullName, p.Id));
        PlayerOption = Players.FirstOrDefault();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (PlayerOption == null) { ErrorText = "Choisissez un joueur."; return; }
        try
        {
            await _shortlists.AddPlayerAsync(_shortlistId, PlayerOption.Value,
                string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim());
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}

public record PlayerShortlistParameter(Guid PlayerId, string PlayerName);

public partial class PlayerShortlistDialogViewModel : ViewModelBase
{
    private readonly IShortlistService _shortlists;
    private PlayerShortlistParameter _player = new(Guid.Empty, "");

    public PlayerShortlistDialogViewModel(IShortlistService shortlists)
    {
        _shortlists = shortlists;
        Title = "Ajouter à une shortlist";
    }

    [ObservableProperty] private Option<Guid>? _shortlistOption;
    [ObservableProperty] private string _newListName = "";
    [ObservableProperty] private string _reason = "";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Guid>> Shortlists { get; } = new();
    public string PlayerName => _player.PlayerName;

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is PlayerShortlistParameter p) _player = p;
        var lists = await _shortlists.GetAllAsync();
        Shortlists.Clear();
        foreach (var s in lists) Shortlists.Add(new Option<Guid>(s.Name, s.Id));
        ShortlistOption = Shortlists.FirstOrDefault();
        OnPropertyChanged(nameof(PlayerName));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            Guid targetId;
            if (!string.IsNullOrWhiteSpace(NewListName))
            {
                var created = await _shortlists.CreateAsync(NewListName.Trim());
                targetId = created.Id;
            }
            else if (ShortlistOption != null)
            {
                targetId = ShortlistOption.Value;
            }
            else
            {
                ErrorText = "Choisissez une shortlist ou créez-en une nouvelle.";
                return;
            }

            await _shortlists.AddPlayerAsync(targetId, _player.PlayerId,
                string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim());
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}
