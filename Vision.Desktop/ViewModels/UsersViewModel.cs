using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class UserRow : ObservableObject
{
    public Guid Id { get; init; }
    [ObservableProperty] private string _username = "";
    [ObservableProperty] private string _displayName = "";
    [ObservableProperty] private UserRole _role;
    [ObservableProperty] private string _roleLabel = "";
    [ObservableProperty] private Guid? _playerId;
    [ObservableProperty] private string _playerName = "—";
    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private string _lastLogin = "Jamais";
    [ObservableProperty] private bool _isTelegramLinked;

    public static UserRow From(UserListItem item) => new()
    {
        Id = item.Id,
        Username = item.Username,
        DisplayName = item.DisplayName,
        Role = item.Role,
        RoleLabel = Labels.RoleLabel(item.Role),
        PlayerId = item.PlayerId,
        PlayerName = string.IsNullOrWhiteSpace(item.PlayerName) ? "—" : item.PlayerName,
        IsActive = item.IsActive,
        LastLogin = item.LastLoginAt?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? "Jamais",
        IsTelegramLinked = item.IsTelegramLinked
    };
}

public record RoleOption(UserRole Role, string Label);

public partial class UsersViewModel : ViewModelBase
{
    private readonly IUserService _users;
    private readonly IPlayerService _players;
    private readonly IDialogService _dialogs;
    private readonly ICurrentUserContext _current;
    private readonly ITelegramLinkService _link;

    public ObservableCollection<UserRow> Users { get; } = [];
    public ObservableCollection<PlayerOption> PlayerOptions { get; } = [];
    public IReadOnlyList<RoleOption> Roles { get; } = Enum.GetValues<UserRole>()
        .Select(r => new RoleOption(r, Labels.RoleLabel(r))).ToList();

    [ObservableProperty] private UserRow? _selectedUser;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _telegramConfigured;
    [ObservableProperty] private string _selectedTelegramText = "Sélectionnez un utilisateur.";

    // Formulaire creation
    [ObservableProperty] private string _newUsername = "";
    [ObservableProperty] private string _newDisplayName = "";
    [ObservableProperty] private string _newPassword = "";
    [ObservableProperty] private UserRole _newRole = UserRole.Scout;
    [ObservableProperty] private Guid? _newPlayerId;
    [ObservableProperty] private string _newEmail = "";
    [ObservableProperty] private string _newPhone = "";

    // Edition utilisateur selectionne
    [ObservableProperty] private UserRole _editRole = UserRole.Scout;
    [ObservableProperty] private Guid? _editPlayerId;
    [ObservableProperty] private string _resetPassword = "";

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public UsersViewModel(IUserService users, IPlayerService players, IDialogService dialogs,
        ICurrentUserContext current, ITelegramLinkService link)
    {
        _users = users;
        _players = players;
        _dialogs = dialogs;
        _current = current;
        _link = link;
        Title = "Utilisateurs";
    }

    public override async Task InitializeAsync(object? parameter)
    {
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = "";
            Users.Clear();
            foreach (var item in await _users.GetAllAsync())
                Users.Add(UserRow.From(item));

            PlayerOptions.Clear();
            PlayerOptions.Add(new PlayerOption(Guid.Empty, "— Aucun —"));
            var players = await _players.GetListAsync(new Application.Models.PlayerFilter());
            foreach (var p in players)
                PlayerOptions.Add(new PlayerOption(p.Id, p.FullName));

            TelegramConfigured = await _link.IsConfiguredAsync();
            RefreshTelegramText();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally { IsBusy = false; }
    }

    partial void OnSelectedUserChanged(UserRow? value)
    {
        if (value == null) return;
        EditRole = value.Role;
        EditPlayerId = value.PlayerId;
        ResetPassword = "";
        StatusMessage = "";
        ErrorMessage = "";
        RefreshTelegramText();
    }

    private void RefreshTelegramText()
    {
        if (SelectedUser == null)
        {
            SelectedTelegramText = "Sélectionnez un utilisateur.";
            return;
        }

        if (!TelegramConfigured)
        {
            SelectedTelegramText = "Aucun bot Telegram configuré (Paramètres > Intégrations).";
            return;
        }

        SelectedTelegramText = SelectedUser.IsTelegramLinked
            ? "Compte Telegram lié."
            : "Aucun compte Telegram lié.";
    }

    // Ouvre le dialogue de liaison pour l'utilisateur selectionne
    [RelayCommand]
    private async Task LinkTelegramAsync()
    {
        if (SelectedUser == null) return;
        if (!TelegramConfigured)
        {
            _dialogs.ShowMessage("Telegram",
                "Aucun bot Telegram n'est configuré. Renseignez le jeton dans Paramètres > Intégrations.");
            return;
        }

        try
        {
            await _dialogs.ShowDialogAsync<TelegramLinkDialogViewModel>(
                new TelegramLinkTarget(SelectedUser.Id, SelectedUser.DisplayName));
            await LoadAsync();
            if (SelectedUser != null)
                SelectedUser = Users.FirstOrDefault(u => u.Id == SelectedUser.Id) ?? SelectedUser;
        }
        catch (Exception ex) { ErrorMessage = TelegramRedaction.Redact(ex.Message); }
    }

    [RelayCommand]
    private async Task UnlinkTelegramAsync()
    {
        if (SelectedUser == null) return;
        if (!_dialogs.Confirm($"Délier le compte Telegram de {SelectedUser.DisplayName} ?")) return;
        try
        {
            ErrorMessage = ""; StatusMessage = "";
            await _link.UnlinkAsync(SelectedUser.Id);
            StatusMessage = "Compte Telegram délié.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = TelegramRedaction.Redact(ex.Message); }
    }

    [RelayCommand]
    private async Task CreateAsync()
    {
        try
        {
            ErrorMessage = ""; StatusMessage = "";
            var playerId = NewRole == UserRole.Player && NewPlayerId.HasValue && NewPlayerId.Value != Guid.Empty
                ? NewPlayerId : null;
            await _users.CreateAsync(new CreateUserRequest(
                NewUsername, NewDisplayName, NewPassword, NewRole, playerId, NewEmail, NewPhone));

            NewUsername = NewDisplayName = NewPassword = NewEmail = NewPhone = "";
            NewRole = UserRole.Scout;
            NewPlayerId = null;
            StatusMessage = "Utilisateur créé. Le changement de mot de passe sera demandé à la première connexion.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task ChangeRoleAsync()
    {
        if (SelectedUser == null) return;
        try
        {
            ErrorMessage = ""; StatusMessage = "";
            await _users.ChangeRoleAsync(SelectedUser.Id, EditRole);
            StatusMessage = "Rôle modifié et journalisé.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task ToggleActiveAsync()
    {
        if (SelectedUser == null) return;
        try
        {
            ErrorMessage = ""; StatusMessage = "";
            await _users.SetActiveAsync(SelectedUser.Id, !SelectedUser.IsActive);
            StatusMessage = SelectedUser.IsActive ? "Utilisateur désactivé." : "Utilisateur activé.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task LinkPlayerAsync()
    {
        if (SelectedUser == null) return;
        try
        {
            ErrorMessage = ""; StatusMessage = "";
            var playerId = EditPlayerId.HasValue && EditPlayerId.Value != Guid.Empty ? EditPlayerId : null;
            await _users.LinkPlayerAsync(SelectedUser.Id, playerId);
            StatusMessage = "Lien joueur mis à jour.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    // Cree un compte pour chaque joueur sans compte, puis affiche les mots de passe une seule fois
    [RelayCommand]
    private async Task CreatePlayerAccountsAsync()
    {
        try
        {
            ErrorMessage = ""; StatusMessage = "";
            var result = await _users.CreateMissingPlayerAccountsAsync();
            if (result.CreatedCount == 0)
            {
                StatusMessage = "Tous les joueurs disposent déjà d'un compte.";
                return;
            }

            StatusMessage = result.CreatedCount == 1
                ? "1 compte joueur créé. Les identifiants ne seront affichés qu'une fois."
                : $"{result.CreatedCount} comptes joueurs créés. Les identifiants ne seront affichés qu'une fois.";

            await _dialogs.ShowDialogAsync<PlayerCredentialsDialogViewModel>(result.Accounts);
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task ResetPasswordAsync()
    {
        if (SelectedUser == null) return;
        try
        {
            ErrorMessage = ""; StatusMessage = "";
            if (string.IsNullOrWhiteSpace(ResetPassword) || ResetPassword.Length < 8)
            {
                ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.";
                return;
            }
            await _users.ResetPasswordAsync(SelectedUser.Id, ResetPassword);
            ResetPassword = "";
            StatusMessage = "Mot de passe réinitialisé. L'utilisateur devra le changer à la prochaine connexion.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }
}

public record PlayerOption(Guid Id, string Name);
