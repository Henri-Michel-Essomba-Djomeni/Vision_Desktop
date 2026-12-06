using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Desktop.Controls;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Choix d'un joueur destinataire
public sealed record PlayerChoice(Guid Id, string Name, Position Position);

// Groupe de postes propose dans le formulaire
public sealed record PositionGroupChoice(string Label, IReadOnlyList<Position> Positions);

public sealed record NotificationTypeChoice(NotificationType Type, string Label);
public sealed record NotificationPriorityChoice(NotificationPriority Priority, string Label);

// Ligne de l'historique des envois
public sealed record NotificationHistoryRow(string DateText, string Title, string SenderName,
    int RecipientCount, string ReadText);

// Ecran d'envoi manuel d'une notification aux joueurs (dans la portee du role)
public partial class SendNotificationViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly INotificationService _notifications;
    private readonly ICurrentUserContext _user;
    private int _previewVersion;

    public ObservableCollection<PlayerChoice> Players { get; } = [];
    public ObservableCollection<PositionGroupChoice> PositionGroups { get; } = [];
    public ObservableCollection<NotificationHistoryRow> History { get; } = [];

    public IReadOnlyList<NotificationTypeChoice> Types { get; } =
    [
        new(NotificationType.Message, "Message"),
        new(NotificationType.TrainingSession, "Séance"),
        new(NotificationType.Instruction, "Consigne")
    ];

    public IReadOnlyList<NotificationPriorityChoice> Priorities { get; } =
    [
        new(NotificationPriority.Low, "Basse"),
        new(NotificationPriority.Normal, "Normale"),
        new(NotificationPriority.High, "Haute"),
        new(NotificationPriority.Urgent, "Urgente")
    ];

    // Mode de destinataires : single / group / all
    [ObservableProperty] private string _recipientMode = "single";
    [ObservableProperty] private bool _isSingleMode = true;
    [ObservableProperty] private bool _isGroupMode;
    [ObservableProperty] private bool _isAllMode;

    [ObservableProperty] private PlayerChoice? _selectedPlayer;
    [ObservableProperty] private PositionGroupChoice? _selectedGroup;
    [ObservableProperty] private NotificationTypeChoice _selectedType = new(NotificationType.Message, "Message");
    [ObservableProperty] private NotificationPriorityChoice _selectedPriority = new(NotificationPriority.Normal, "Normale");

    [ObservableProperty, NotifyPropertyChangedFor(nameof(TitleLengthText), nameof(PreviewTitle))]
    private string _title = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BodyLengthText), nameof(PreviewBody))]
    private string _body = "";

    [ObservableProperty] private int _recipientCount;
    [ObservableProperty] private int _missingAccountCount;
    [ObservableProperty] private string _previewRecipientsText = "Aucun destinataire sélectionné.";
    [ObservableProperty] private string _missingAccountText = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _hasHistory;
    [ObservableProperty] private bool _historyEmpty = true;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool HasMissingAccounts => MissingAccountCount > 0;
    public string TitleLengthText => $"{Title.Length}/80";
    public string BodyLengthText => $"{Body.Length}/500";
    public string PreviewTitle => string.IsNullOrWhiteSpace(Title) ? "Titre de la notification" : Title;
    public string PreviewBody => string.IsNullOrWhiteSpace(Body) ? "Le message apparaîtra ici." : Body;
    public string PreviewTypeLabel => SelectedType.Label;
    public BadgeKind PreviewPriorityKind => Mappers.NotificationPriorityKind(SelectedPriority.Priority);

    public SendNotificationViewModel(IPlayerService players, INotificationService notifications, ICurrentUserContext user)
    {
        _players = players;
        _notifications = notifications;
        _user = user;
        Title = "Envoyer une notification";

        // Reference les instances de la liste pour que les ComboBox affichent la selection
        SelectedType = Types[0];
        SelectedPriority = Priorities.First(p => p.Priority == NotificationPriority.Normal);
    }

    public override async Task InitializeAsync(object? parameter)
    {
        if (!_user.Can(Permission.SendNotifications))
        {
            ErrorMessage = "Votre rôle ne permet pas d'envoyer des notifications.";
            return;
        }

        try
        {
            await LoadPlayersAsync();
            await LoadHistoryAsync();
            await RefreshRecipientsAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private async Task LoadPlayersAsync()
    {
        var list = await _players.GetListAsync(new PlayerFilter());
        Players.Clear();
        foreach (var p in list.OrderBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase))
            Players.Add(new PlayerChoice(p.Id, p.FullName, p.Position));

        // Seuls les groupes entièrement dans la portée du rôle sont proposes
        var allowed = _user.AllowedPositions();
        PositionGroups.Clear();
        foreach (var group in BuildPositionGroups())
        {
            if (group.Positions.All(allowed.Contains))
                PositionGroups.Add(group);
        }

        SelectedPlayer = Players.FirstOrDefault();
        SelectedGroup = PositionGroups.FirstOrDefault();
    }

    private async Task LoadHistoryAsync()
    {
        History.Clear();
        foreach (var batch in await _notifications.GetSentBatchesAsync())
        {
            History.Add(new NotificationHistoryRow(
                batch.SentAt.ToString("dd/MM/yyyy HH:mm", Labels.Culture),
                batch.Title,
                batch.SenderName,
                batch.RecipientCount,
                $"{batch.ReadCount}/{batch.RecipientCount}"));
        }
        HasHistory = History.Count > 0;
        HistoryEmpty = !HasHistory;
    }

    // Destinataires reellement cibles selon le mode choisi
    public IReadOnlyList<Guid> BuildRecipientIds()
    {
        var ids = new List<Guid>();
        switch (RecipientMode)
        {
            case "single":
                if (SelectedPlayer != null) ids.Add(SelectedPlayer.Id);
                break;
            case "group":
                if (SelectedGroup != null)
                {
                    var positions = SelectedGroup.Positions.ToHashSet();
                    ids.AddRange(Players.Where(p => positions.Contains(p.Position)).Select(p => p.Id));
                }
                break;
            case "all":
                ids.AddRange(Players.Select(p => p.Id));
                break;
        }
        return ids;
    }

    // Apercu : combien de destinataires ont un compte, combien n'en ont pas
    private async Task RefreshRecipientsAsync()
    {
        var version = ++_previewVersion;
        var ids = BuildRecipientIds();
        RecipientCount = ids.Count;

        if (ids.Count == 0)
        {
            MissingAccountCount = 0;
            MissingAccountText = "";
            PreviewRecipientsText = "Aucun destinataire sélectionné.";
            OnPropertyChanged(nameof(HasMissingAccounts));
            return;
        }

        try
        {
            var preview = await _notifications.PreviewSendToPlayersAsync(ids);
            if (version != _previewVersion) return;

            RecipientCount = preview.TotalPlayers;
            MissingAccountCount = preview.PlayersWithoutAccount;
            PreviewRecipientsText = preview.PlayersWithAccount == 1
                ? "1 destinataire recevra la notification."
                : $"{preview.PlayersWithAccount} destinataires recevront la notification.";
            MissingAccountText = preview.PlayersWithoutAccount switch
            {
                0 => "",
                1 => "1 joueur n'a pas de compte et ne recevra rien.",
                _ => $"{preview.PlayersWithoutAccount} joueurs n'ont pas de compte et ne recevront rien."
            };
            OnPropertyChanged(nameof(HasMissingAccounts));
        }
        catch (Exception ex)
        {
            if (version == _previewVersion) PreviewRecipientsText = ex.Message;
        }
    }

    [RelayCommand]
    private async Task SendAsync()
    {
        ErrorMessage = "";
        StatusMessage = "";

        if (string.IsNullOrWhiteSpace(Title))
        {
            ErrorMessage = "Le titre est obligatoire.";
            return;
        }
        if (Title.Trim().Length > 80)
        {
            ErrorMessage = "Le titre ne doit pas dépasser 80 caractères.";
            return;
        }
        if (string.IsNullOrWhiteSpace(Body))
        {
            ErrorMessage = "Le message est obligatoire.";
            return;
        }
        if (Body.Trim().Length > 500)
        {
            ErrorMessage = "Le message ne doit pas dépasser 500 caractères.";
            return;
        }

        var ids = BuildRecipientIds();
        if (ids.Count == 0)
        {
            ErrorMessage = "Sélectionnez au moins un destinataire.";
            return;
        }

        try
        {
            IsBusy = true;
            var preview = await _notifications.PreviewSendToPlayersAsync(ids);
            var sent = await _notifications.SendToPlayersAsync(ids, Title.Trim(), Body.Trim(),
                SelectedType.Type, priority: SelectedPriority.Priority);

            StatusMessage = sent == 1 ? "1 destinataire notifié." : $"{sent} destinataires notifiés.";
            if (preview.PlayersWithoutAccount > 0)
                StatusMessage += $" {preview.PlayersWithoutAccount} joueur(s) sans compte n'ont rien reçu.";

            Title = "";
            Body = "";
            await RefreshRecipientsAsync();
            await LoadHistoryAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SetRecipientMode(string mode) => RecipientMode = mode;

    [RelayCommand]
    private async Task RefreshAsync()
    {
        ErrorMessage = "";
        StatusMessage = "";
        await LoadPlayersAsync();
        await LoadHistoryAsync();
        await RefreshRecipientsAsync();
    }

    partial void OnRecipientModeChanged(string value)
    {
        IsSingleMode = value == "single";
        IsGroupMode = value == "group";
        IsAllMode = value == "all";
        _ = RefreshRecipientsAsync();
    }

    partial void OnSelectedPlayerChanged(PlayerChoice? value)
    {
        if (IsSingleMode) _ = RefreshRecipientsAsync();
    }

    partial void OnSelectedGroupChanged(PositionGroupChoice? value)
    {
        if (IsGroupMode) _ = RefreshRecipientsAsync();
    }

    partial void OnSelectedTypeChanged(NotificationTypeChoice value) =>
        OnPropertyChanged(nameof(PreviewTypeLabel));

    partial void OnSelectedPriorityChanged(NotificationPriorityChoice value) =>
        OnPropertyChanged(nameof(PreviewPriorityKind));

    private static IReadOnlyList<PositionGroupChoice> BuildPositionGroups() =>
    [
        new("Gardiens", [Position.Goalkeeper]),
        new("Défenseurs", [Position.CentreBack, Position.FullBack]),
        new("Milieux", [Position.DefensiveMid, Position.CentralMid, Position.AttackingMid]),
        new("Attaquants", [Position.Winger, Position.Striker])
    ];
}
