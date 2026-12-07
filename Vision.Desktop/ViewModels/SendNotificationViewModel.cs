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

// Texte pre-rempli depuis l'assistant IA : rien n'est envoye avant relecture et clic
public sealed record NotificationComposePreset(string Title, string Body);

// Ecran d'envoi manuel d'une notification aux joueurs (dans la portee du role)
public partial class SendNotificationViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly INotificationService _notifications;
    private readonly ICurrentUserContext _user;
    private readonly ITelegramBotClient _telegram;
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
    private string _notificationTitle = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BodyLengthText), nameof(PreviewBody))]
    private string _body = "";

    [ObservableProperty] private int _recipientCount;
    [ObservableProperty] private int _missingAccountCount;
    [ObservableProperty] private string _previewRecipientsText = "Aucun destinataire sélectionné.";
    [ObservableProperty] private string _missingAccountText = "";

    // Canaux d'envoi et joueurs sans liaison Telegram
    [ObservableProperty] private bool _sendInApp = true;
    [ObservableProperty] private bool _sendTelegram;
    [ObservableProperty] private bool _telegramConfigured;
    [ObservableProperty] private int _playersWithoutTelegram;
    [ObservableProperty] private string _telegramMissingText = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasWarning))] private string _warningMessage = "";
    [ObservableProperty] private bool _hasHistory;
    [ObservableProperty] private bool _historyEmpty = true;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool HasWarning => !string.IsNullOrEmpty(WarningMessage);
    public bool HasMissingAccounts => MissingAccountCount > 0;
    public bool HasTelegramMissing => SendTelegram && PlayersWithoutTelegram > 0;
    public string TitleLengthText => $"{NotificationTitle.Length}/80";
    public string BodyLengthText => $"{Body.Length}/500";
    public string PreviewTitle => string.IsNullOrWhiteSpace(NotificationTitle) ? "Titre de la notification" : NotificationTitle;
    public string PreviewBody => string.IsNullOrWhiteSpace(Body) ? "Le message apparaîtra ici." : Body;
    public string PreviewTypeLabel => SelectedType.Label;
    public BadgeKind PreviewPriorityKind => Mappers.NotificationPriorityKind(SelectedPriority.Priority);

    public SendNotificationViewModel(IPlayerService players, INotificationService notifications,
        ICurrentUserContext user, ITelegramBotClient telegram)
    {
        _players = players;
        _notifications = notifications;
        _user = user;
        _telegram = telegram;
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
            await LoadChannelConfigAsync();
            await LoadPlayersAsync();
            await LoadHistoryAsync();
            await RefreshRecipientsAsync();
            if (parameter is NotificationComposePreset preset)
            {
                NotificationTitle = preset.Title;
                Body = preset.Body;
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    // Detecte la presence d'un jeton Telegram pour activer la case correspondante
    private async Task LoadChannelConfigAsync()
    {
        try { TelegramConfigured = await _telegram.IsConfiguredAsync(); }
        catch { TelegramConfigured = false; }

        if (!TelegramConfigured) SendTelegram = false;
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
            PlayersWithoutTelegram = 0;
            TelegramMissingText = "";
            PreviewRecipientsText = "Aucun destinataire sélectionné.";
            OnPropertyChanged(nameof(HasMissingAccounts));
            OnPropertyChanged(nameof(HasTelegramMissing));
            return;
        }

        try
        {
            var preview = await _notifications.PreviewSendToPlayersAsync(ids, includeTelegram: SendTelegram);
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

            PlayersWithoutTelegram = SendTelegram ? preview.PlayersWithoutTelegram : 0;
            TelegramMissingText = PlayersWithoutTelegram switch
            {
                0 => "",
                1 => "1 joueur n'a pas lié Telegram et sera ignoré pour ce canal.",
                _ => $"{PlayersWithoutTelegram} joueurs n'ont pas lié Telegram et seront ignorés pour ce canal."
            };

            OnPropertyChanged(nameof(HasMissingAccounts));
            OnPropertyChanged(nameof(HasTelegramMissing));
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
        WarningMessage = "";

        if (string.IsNullOrWhiteSpace(NotificationTitle))
        {
            ErrorMessage = "Le titre est obligatoire.";
            return;
        }
        if (NotificationTitle.Trim().Length > 80)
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
        if (!SendInApp && !SendTelegram)
        {
            ErrorMessage = "Sélectionnez au moins un canal d'envoi.";
            return;
        }
        if (SendTelegram && !TelegramConfigured)
        {
            ErrorMessage = "Le canal Telegram n'est pas configuré.";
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
            var channels = new NotificationChannelOptions(SendInApp, SendTelegram);
            var result = await _notifications.SendToPlayersWithChannelsAsync(ids, NotificationTitle.Trim(), Body.Trim(),
                channels, SelectedType.Type, priority: SelectedPriority.Priority);

            // L'envoi dans l'application reste le socle ; Telegram est un complement
            if (SendInApp)
            {
                StatusMessage = result.InAppCount == 1
                    ? "1 destinataire notifié dans l'application."
                    : $"{result.InAppCount} destinataires notifiés dans l'application.";
                if (result.PlayersWithoutTelegram > 0 && SendTelegram)
                    StatusMessage += $" {result.PlayersWithoutTelegram} joueur(s) sans Telegram ignoré(s).";
            }
            else
            {
                StatusMessage = "Notification Telegram traitée.";
            }

            if (SendTelegram)
            {
                if (result.TelegramSent > 0)
                    StatusMessage += $" {result.TelegramSent} message(s) Telegram envoyé(s).";

                if (result.TelegramFailed > 0)
                {
                    var reason = string.IsNullOrWhiteSpace(result.TelegramError)
                        ? "Telegram est injoignable ou le compte n'est pas lié."
                        : result.TelegramError;
                    WarningMessage = SendInApp
                        ? $"L'envoi dans l'application a réussi, mais {result.TelegramFailed} message(s) Telegram ont échoué : {reason}"
                        : $"Échec de l'envoi Telegram : {reason}";
                }
            }

            NotificationTitle = "";
            Body = "";
            await RefreshRecipientsAsync();
            await LoadHistoryAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = TelegramRedaction.Redact(ex.Message);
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
        WarningMessage = "";
        await LoadChannelConfigAsync();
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

    partial void OnSendTelegramChanged(bool value)
    {
        OnPropertyChanged(nameof(HasTelegramMissing));
        _ = RefreshRecipientsAsync();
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
