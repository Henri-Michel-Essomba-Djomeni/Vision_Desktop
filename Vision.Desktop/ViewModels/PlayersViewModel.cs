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

public record PlayerRow(Guid Id, string Initials, string FullName, int Age, string PositionText, string ClubName,
    string FootText, double Score, string ScoreText, string ProfileText, BadgeKind ProfileKind,
    string StatusText, BadgeKind StatusKind);

public partial class PlayersViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly INavigationService _nav;
    private readonly IDialogService _dialogs;
    private readonly IReportService _reports;
    private readonly IFileDialogService _files;
    private IReadOnlyList<PlayerListItem> _lastList = Array.Empty<PlayerListItem>();
    private int _version;
    private bool _suspend;

    public PlayersViewModel(IPlayerService players, INavigationService nav, IDialogService dialogs,
        IReportService reports, IFileDialogService files)
    {
        _players = players;
        _nav = nav;
        _dialogs = dialogs;
        _reports = reports;
        _files = files;
        Title = "Joueurs";
    }

    [ObservableProperty] private string _searchText = "";
    // Les listes utilisent l'element complet (Option) car une valeur null ne se selectionne pas dans un ComboBox
    [ObservableProperty] private Option<Position?>? _positionOption;
    [ObservableProperty] private Option<PlayerStatus?>? _statusOption;
    [ObservableProperty] private Option<Guid?>? _clubOption;
    [ObservableProperty] private int? _minAge;
    [ObservableProperty] private int? _maxAge;
    [ObservableProperty] private PlayerSortBy _sortBy = PlayerSortBy.Score;
    [ObservableProperty] private bool _descending = true;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsEmpty))] private int _count;
    [ObservableProperty] private string _countText = "";

    public bool IsEmpty => Count == 0 && !IsBusy;

    public ObservableCollection<PlayerRow> Items { get; } = new();
    public ObservableCollection<Option<Position?>> Positions { get; } = new();
    public ObservableCollection<Option<PlayerStatus?>> Statuses { get; } = new();
    public ObservableCollection<Option<Guid?>> Clubs { get; } = new();
    public IReadOnlyList<Option<PlayerSortBy>> SortOptions { get; } = new List<Option<PlayerSortBy>>
    {
        new("Score de talent", PlayerSortBy.Score), new("Nom", PlayerSortBy.Name),
        new("Âge", PlayerSortBy.Age), new("Poste", PlayerSortBy.Position)
    };
    public string SortDirectionText => Descending ? "Ordre décroissant" : "Ordre croissant";

    partial void OnSearchTextChanged(string value) => Reload();
    partial void OnPositionOptionChanged(Option<Position?>? value) => Reload();
    partial void OnStatusOptionChanged(Option<PlayerStatus?>? value) => Reload();
    partial void OnClubOptionChanged(Option<Guid?>? value) => Reload();
    partial void OnMinAgeChanged(int? value) => Reload();
    partial void OnMaxAgeChanged(int? value) => Reload();
    partial void OnSortByChanged(PlayerSortBy value) => Reload();
    partial void OnDescendingChanged(bool value) { OnPropertyChanged(nameof(SortDirectionText)); Reload(); }

    private void Reload() { if (!_suspend) _ = LoadAsync(); }

    public override async Task InitializeAsync(object? parameter)
    {
        _suspend = true;
        if (parameter is string s) SearchText = s;
        _suspend = false;

        Positions.Clear();
        Positions.Add(new("Tous les postes", null));
        foreach (var p in Enum.GetValues<Position>()) Positions.Add(new(Labels.Position(p), p));

        Statuses.Clear();
        Statuses.Add(new("Tous (hors archivés)", null));
        foreach (var st in Enum.GetValues<PlayerStatus>()) Statuses.Add(new(StatusText(st), st));

        Clubs.Clear();
        Clubs.Add(new("Tous les clubs", null));
        foreach (var c in await _players.GetClubsAsync()) Clubs.Add(new(c.Name, c.Id));

        _suspend = true;
        PositionOption = Positions[0]; StatusOption = Statuses[0]; ClubOption = Clubs[0];
        _suspend = false;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        int version = ++_version;
        IsBusy = true;
        try
        {
            var list = await _players.GetListAsync(new PlayerFilter
            {
                SearchText = SearchText, Position = PositionOption?.Value, Status = StatusOption?.Value, ClubId = ClubOption?.Value,
                MinAge = MinAge, MaxAge = MaxAge, SortBy = SortBy, Descending = Descending
            });
            if (version != _version) return; // une recherche plus recente est en cours

            _lastList = list;
            Items.Clear();
            foreach (var i in list)
                Items.Add(new PlayerRow(i.Id, Mappers.Initials(i.FullName), i.FullName, i.Age, Labels.Position(i.Position),
                    i.ClubName, FootText(i.Foot), i.TalentScore, Math.Round(i.TalentScore).ToString("0"),
                    Mappers.ProfileText(i.Profile), Mappers.ProfileKind(i.Profile),
                    StatusText(i.Status), Mappers.PlayerStatusKind(i.Status)));
            Count = Items.Count;
            CountText = Count == 1 ? "1 joueur" : $"{Count} joueurs";
        }
        finally { if (version == _version) IsBusy = false; OnPropertyChanged(nameof(IsEmpty)); }
    }

    [RelayCommand]
    private void ResetFilters()
    {
        _suspend = true;
        SearchText = "";
        PositionOption = Positions.FirstOrDefault(); StatusOption = Statuses.FirstOrDefault(); ClubOption = Clubs.FirstOrDefault();
        MinAge = null; MaxAge = null;
        SortBy = PlayerSortBy.Score; Descending = true;
        _suspend = false;
        _ = LoadAsync();
    }

    [RelayCommand] private void ToggleSort() => Descending = !Descending;

    [RelayCommand] private void OpenPlayer(Guid id) => _nav.NavigateTo<PlayerProfileViewModel>(id);

    [RelayCommand]
    private async Task NewPlayerAsync()
    {
        if (await _dialogs.ShowDialogAsync<PlayerEditViewModel>(null)) await LoadAsync();
    }

    [RelayCommand]
    private async Task EditPlayerAsync(Guid id)
    {
        if (await _dialogs.ShowDialogAsync<PlayerEditViewModel>(id)) await LoadAsync();
    }

    [RelayCommand]
    private async Task AddToShortlistAsync(Guid id)
    {
        var name = Items.FirstOrDefault(i => i.Id == id)?.FullName ?? "Joueur";
        if (await _dialogs.ShowDialogAsync<PlayerShortlistDialogViewModel>(new PlayerShortlistParameter(id, name)))
            _dialogs.ShowMessage("Shortlist", $"{name} a été ajouté à une shortlist.");
    }

    [RelayCommand]
    private async Task ArchiveAsync(Guid id)
    {
        if (!_dialogs.Confirm("Archiver ce joueur ? Il disparaîtra de la liste (ses données sont conservées).")) return;
        await _players.ArchiveAsync(id);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        if (_lastList.Count == 0)
        {
            _dialogs.ShowMessage("Export CSV", "Aucun joueur à exporter.");
            return;
        }
        var path = _files.PickSaveFile("vision-joueurs.csv", "Fichiers CSV (*.csv)|*.csv");
        if (path == null) return;
        try
        {
            await _reports.ExportPlayersCsvAsync(_lastList, path);
            _dialogs.ShowMessage("Export CSV", $"{_lastList.Count} joueur(s) exporté(s) :\n{path}");
        }
        catch (Exception ex) { _dialogs.ShowMessage("Export CSV", "Export impossible : " + ex.Message); }
    }

    [RelayCommand]
    private async Task ImportPlayersAsync()
    {
        if (await _dialogs.ShowDialogAsync<ImportPlayersDialogViewModel>())
            await LoadAsync();
    }

    public static string FootText(Foot f) => f switch { Foot.Left => "Gauche", Foot.Right => "Droit", _ => "Les deux" };

    public static string StatusText(PlayerStatus s) => s switch
    {
        PlayerStatus.Tracked => "Suivi", PlayerStatus.InSquad => "Dans l'effectif",
        PlayerStatus.Shortlisted => "Shortlist", _ => "Archivé"
    };

    public static BadgeKind StatusKind(PlayerStatus s) => s switch
    {
        PlayerStatus.InSquad => BadgeKind.Success, PlayerStatus.Shortlisted => BadgeKind.Info,
        PlayerStatus.Archived => BadgeKind.Danger, _ => BadgeKind.Neutral
    };
}
