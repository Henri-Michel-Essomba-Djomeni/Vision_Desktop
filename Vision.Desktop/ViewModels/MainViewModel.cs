using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly INavigationService _nav;
    private readonly ISessionService _session;
    private readonly IAlertService _alerts;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private ViewModelBase? _currentViewModel;
    [ObservableProperty] private string _currentKey = "";
    [ObservableProperty] private int _alertCount;
    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _userName = "";
    [ObservableProperty] private string _userRole = "";
    [ObservableProperty] private string _userInitials = "";

    public event EventHandler? FocusSearchRequested;

    private static readonly Dictionary<string, string> Titles = new()
    {
        ["dashboard"] = "Tableau de bord", ["players"] = "Joueurs", ["talents"] = "Détection de talents",
        ["compare"] = "Comparateur", ["career"] = "Carrière", ["medical"] = "Médical", ["matches"] = "Matchs",
        ["shortlists"] = "Shortlists", ["reports"] = "Rapports", ["settings"] = "Paramètres"
    };

    public MainViewModel(INavigationService nav, ISessionService session, IAlertService alerts, IDialogService dialogs)
    {
        _dialogs = dialogs;
        _nav = nav;
        _session = session;
        _alerts = alerts;
        _nav.CurrentChanged += (_, _) => CurrentViewModel = _nav.Current;
        _session.Changed += (_, _) => OnSessionChanged();
        _alerts.Changed += (_, _) => AlertCount = _alerts.Count;
        _nav.NavigateTo<LoginViewModel>();
    }

    private void OnSessionChanged()
    {
        var user = _session.CurrentUser;
        IsLoggedIn = user != null;
        if (user == null)
        {
            CurrentKey = "";
            UserName = UserRole = UserInitials = "";
            _alerts.Set(0);
            _nav.NavigateTo<LoginViewModel>();
            return;
        }
        UserName = user.DisplayName;
        UserRole = user.Role == Domain.Enums.UserRole.Admin ? "Administrateur" : "Scout";
        UserInitials = Mappers.Initials(user.DisplayName);
        Navigate("dashboard");
    }

    // Les ecrans reels remplacent PlaceholderViewModel phase apres phase
    [RelayCommand]
    private void Navigate(string key)
    {
        CurrentKey = key;
        switch (key)
        {
            case "dashboard":
                _nav.NavigateTo<DashboardViewModel>();
                break;
            case "players":
                _nav.NavigateTo<PlayersViewModel>();
                break;
            case "matches":
                _nav.NavigateTo<MatchesViewModel>();
                break;
            case "talents":
                _nav.NavigateTo<TalentDetectionViewModel>();
                break;
            case "compare":
                _nav.NavigateTo<ComparisonViewModel>();
                break;
            case "career":
                _nav.NavigateTo<CareerViewModel>();
                break;
            case "medical":
                _nav.NavigateTo<MedicalViewModel>();
                break;
            case "shortlists":
                _nav.NavigateTo<ShortlistsViewModel>();
                break;
            case "reports":
                _nav.NavigateTo<ReportsViewModel>();
                break;
            case "settings":
                _nav.NavigateTo<SettingsViewModel>();
                break;
            default:
                _nav.NavigateTo<PlaceholderViewModel>(Titles.GetValueOrDefault(key, key));
                break;
        }
    }

    [RelayCommand] private void Logout() => _session.SetUser(null);
    [RelayCommand]
    private async Task NewPlayerAsync()
    {
        if (await _dialogs.ShowDialogAsync<PlayerEditViewModel>(null)) Navigate("players");
    }

    [RelayCommand]
    private void Search()
    {
        CurrentKey = "players";
        _nav.NavigateTo<PlayersViewModel>(SearchText);
    }
    [RelayCommand] private void FocusSearch() => FocusSearchRequested?.Invoke(this, EventArgs.Empty);
}
