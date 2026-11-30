using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly INavigationService _nav;
    private readonly ISessionService _session;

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

    public MainViewModel(INavigationService nav, ISessionService session)
    {
        _nav = nav;
        _session = session;
        _nav.CurrentChanged += (_, _) => CurrentViewModel = _nav.Current;
        _session.Changed += (_, _) => OnSessionChanged();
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
            _nav.NavigateTo<LoginViewModel>();
            return;
        }
        UserName = user.DisplayName;
        UserRole = user.Role == Domain.Enums.UserRole.Admin ? "Administrateur" : "Scout";
        UserInitials = string.Concat(user.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpper(p[0])));
        Navigate("dashboard");
    }

    // Les ecrans reels remplaceront PlaceholderViewModel phase apres phase
    [RelayCommand]
    private void Navigate(string key)
    {
        CurrentKey = key;
        switch (key)
        {
            default:
                _nav.NavigateTo<PlaceholderViewModel>(Titles.GetValueOrDefault(key, key));
                break;
        }
    }

    [RelayCommand] private void Logout() => _session.SetUser(null);
    [RelayCommand] private void NewPlayer() => Navigate("players");
    [RelayCommand] private void Search() => Navigate("players");
    [RelayCommand] private void FocusSearch() => FocusSearchRequested?.Invoke(this, EventArgs.Empty);
}
