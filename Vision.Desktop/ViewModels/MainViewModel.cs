using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly INavigationService _nav;
    private readonly ISessionService _session;
    private readonly NotificationCenterViewModel _notifications;
    private readonly IDialogService _dialogs;
    private readonly IPermissionService _permissions;
    private readonly ISpeechService _speech;
    private readonly ISnapshotService _snapshots;

    [ObservableProperty] private ViewModelBase? _currentViewModel;
    [ObservableProperty] private string _currentKey = "";
    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _userName = "";
    [ObservableProperty] private string _userRoleLabel = "";
    [ObservableProperty] private string _userInitials = "";

    [ObservableProperty] private bool _showPlayers;
    [ObservableProperty] private bool _showTalents;
    [ObservableProperty] private bool _showCompare;
    [ObservableProperty] private bool _showCareer;
    [ObservableProperty] private bool _showMedical;
    [ObservableProperty] private bool _showMatches;
    [ObservableProperty] private bool _showShortlists;
    [ObservableProperty] private bool _showSendNotifications;
    [ObservableProperty] private bool _showReports;
    [ObservableProperty] private bool _showVideos;
    [ObservableProperty] private bool _showAssistant;
    [ObservableProperty] private bool _showPublications;
    [ObservableProperty] private bool _showPolls;
    [ObservableProperty] private bool _showTactics;
    [ObservableProperty] private bool _showUsers;
    [ObservableProperty] private bool _showSettings;
    [ObservableProperty] private bool _isPlayerRole;

    public event EventHandler? FocusSearchRequested;

    private static readonly Dictionary<string, string> Titles = new()
    {
        ["dashboard"] = "Tableau de bord", ["players"] = "Joueurs", ["talents"] = "Détection de talents",
        ["compare"] = "Comparateur", ["career"] = "Carrière", ["medical"] = "Médical", ["matches"] = "Matchs",
        ["shortlists"] = "Shortlists", ["send-notifications"] = "Envoyer une notification",
        ["reports"] = "Rapports", ["videos"] = "Vidéos", ["assistant"] = "Assistant IA", ["publications"] = "Publications", ["polls"] = "Sondages", ["tactics"] = "Tactique", ["settings"] = "Paramètres",
        ["users"] = "Utilisateurs", ["my-space"] = "Mon espace", ["my-matches"] = "Mes matchs", ["my-goals"] = "Mes objectifs"
    };

    public MainViewModel(INavigationService nav, ISessionService session, NotificationCenterViewModel notifications,
        IDialogService dialogs, IPermissionService permissions, ISpeechService speech, ISnapshotService snapshots)
    {
        _dialogs = dialogs;
        _nav = nav;
        _session = session;
        _notifications = notifications;
        _permissions = permissions;
        _speech = speech;
        _snapshots = snapshots;
        _nav.CurrentChanged += (_, _) => CurrentViewModel = _nav.Current;
        _session.Changed += (_, _) => OnSessionChanged();
        _nav.NavigateTo<LoginViewModel>();
    }

    // Changement d'ecran : la lecture vocale en cours s'arrete toujours
    partial void OnCurrentViewModelChanged(ViewModelBase? value) => _speech.Stop();

    // Connexion : instantanes du jour (le joueur pour lui-meme, le staff pour son perimetre)
    private async Task CaptureSnapshotsOnLoginAsync(UserRole role, Guid? playerId)
    {
        try
        {
            if (role == UserRole.Player && playerId.HasValue)
                await _snapshots.CaptureAsync(playerId.Value);
            else if (role != UserRole.Player)
                await _snapshots.CaptureAllAsync();
        }
        catch (Exception ex)
        {
            CrashLogService.TryWrite(ex, "Instantanés de connexion (arrière-plan)");
        }
    }

    // Panneau de notifications expose a la fenetre principale
    public NotificationCenterViewModel Notifications => _notifications;

    private void OnSessionChanged()
    {
        var user = _session.CurrentUser;
        IsLoggedIn = user != null;
        if (user == null)
        {
            CurrentKey = "";
            UserName = UserRoleLabel = UserInitials = "";
            ResetMenu();
            _notifications.Stop();
            _nav.NavigateTo<LoginViewModel>();
            return;
        }

        UserName = user.DisplayName;
        UserRoleLabel = Labels.RoleLabel(user.Role);
        UserInitials = Mappers.Initials(user.DisplayName);
        ApplyMenu(user.Role);
        Navigate(DefaultKey(user.Role));
        _ = CaptureSnapshotsOnLoginAsync(user.Role, user.PlayerId);
        _ = _notifications.StartAsync();
    }

    private void ApplyMenu(UserRole role)
    {
        var menu = MenuProvider.GetMenu(role, _permissions);
        var keys = menu.Select(m => m.Key).ToHashSet();
        IsPlayerRole = role == UserRole.Player;
        ShowPlayers = keys.Contains("players");
        ShowTalents = keys.Contains("talents");
        ShowCompare = keys.Contains("compare");
        ShowCareer = keys.Contains("career");
        ShowMedical = keys.Contains("medical");
        ShowMatches = keys.Contains("matches");
        ShowShortlists = keys.Contains("shortlists");
        ShowSendNotifications = keys.Contains("send-notifications");
        ShowReports = keys.Contains("reports");
        ShowVideos = keys.Contains("videos");
        ShowAssistant = keys.Contains("assistant");
        ShowPublications = keys.Contains("publications");
        ShowPolls = keys.Contains("polls");
        ShowTactics = keys.Contains("tactics");
        ShowUsers = keys.Contains("users");
        ShowSettings = keys.Contains("settings");
    }

    private void ResetMenu()
    {
        IsPlayerRole = ShowPlayers = ShowTalents = ShowCompare = ShowCareer = ShowMedical =
            ShowMatches = ShowShortlists = ShowSendNotifications = ShowReports = ShowVideos = ShowAssistant = ShowPublications = ShowPolls = ShowTactics = ShowUsers = ShowSettings = false;
    }

    private static string DefaultKey(UserRole role) => role == UserRole.Player ? "my-space" : "dashboard";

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
            case "my-matches":
                _nav.NavigateTo<MatchesViewModel>();
                break;
            case "talents":
                _nav.NavigateTo<TalentDetectionViewModel>();
                break;
            case "compare":
                _nav.NavigateTo<ComparisonViewModel>();
                break;
            case "career":
            case "my-goals":
                _nav.NavigateTo<CareerViewModel>();
                break;
            case "medical":
                _nav.NavigateTo<MedicalViewModel>();
                break;
            case "shortlists":
                _nav.NavigateTo<ShortlistsViewModel>();
                break;
            case "send-notifications":
                _nav.NavigateTo<SendNotificationViewModel>();
                break;
            case "reports":
                _nav.NavigateTo<ReportsViewModel>();
                break;
            case "videos":
                _nav.NavigateTo<VideosViewModel>();
                break;
            case "assistant":
                _nav.NavigateTo<AssistantViewModel>();
                break;
            case "publications":
                _nav.NavigateTo<PublicationsViewModel>();
                break;
            case "polls":
                _nav.NavigateTo<PollsViewModel>();
                break;
            case "tactics":
                _nav.NavigateTo<TacticsViewModel>();
                break;
            case "users":
                _nav.NavigateTo<UsersViewModel>();
                break;
            case "settings":
                _nav.NavigateTo<SettingsViewModel>();
                break;
            case "my-space":
                _nav.NavigateTo<MySpaceViewModel>();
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
        if (_session is not ICurrentUserContext ctx || !ctx.Can(Permission.ViewAllPlayers)) return;
        CurrentKey = "players";
        _nav.NavigateTo<PlayersViewModel>(SearchText);
    }

    [RelayCommand] private void FocusSearch() => FocusSearchRequested?.Invoke(this, EventArgs.Empty);
}
