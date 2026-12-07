using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Speech;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Choix de joueur (ou Effectif quand Id est null) affiche dans la liste deroulante
public sealed record AssistantPlayerChoice(Guid? Id, string Label);

// Modele de demande preconfigure par role
public sealed record AssistantTemplateChoice(string Key, string Label);

// Ligne d'historique d'une session d'assistant
public sealed record AssistantSessionRow(AssistantSessionInfo Info, string TemplateLabel)
{
    public string Label =>
        $"{Info.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", Labels.Culture)} · {TemplateLabel}";
    public bool IsDemo => Info.IsDemo;
}

// Recommandation affichee en carte coloree selon sa priorite
public sealed record AssistantRecommendationRow(string Title, string Detail, string Priority)
{
    public BadgeKind Kind => Priority switch
    {
        "haute" => BadgeKind.Danger,
        "basse" => BadgeKind.Info,
        _ => BadgeKind.Warning
    };
    public string PriorityLabel => Priority switch
    {
        "haute" => "Priorité haute",
        "basse" => "Priorité basse",
        _ => "Priorité moyenne"
    };
}

public partial class AssistantViewModel : ViewModelBase
{
    private static readonly HashSet<UserRole> SquadRoles =
    [
        UserRole.President, UserRole.VicePresident, UserRole.Admin, UserRole.HeadCoach
    ];

    private readonly IAssistantService _assistant;
    private readonly IPlayerService _players;
    private readonly IAppSettingService _appSettings;
    private readonly ISpeechService _speech;
    private readonly INavigationService _nav;
    private readonly IDialogService _dialogs;
    private readonly ISessionService _session;

    private CancellationTokenSource? _generationCts;

    public ObservableCollection<AssistantPlayerChoice> PlayerOptions { get; } = [];
    public ObservableCollection<AssistantTemplateChoice> TemplateOptions { get; } = [];
    public ObservableCollection<AssistantSessionRow> Sessions { get; } = [];
    public ObservableCollection<AssistantRecommendationRow> Recommendations { get; } = [];
    public ObservableCollection<string> Cautions { get; } = [];

    [ObservableProperty] private AssistantPlayerChoice? _selectedPlayer;
    [ObservableProperty] private AssistantTemplateChoice? _selectedTemplate;
    [ObservableProperty] private string _question = "";
    [ObservableProperty] private bool _isGenerating;
    [ObservableProperty] private string _generationStepText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private AssistantSessionRow? _selectedSession;
    [ObservableProperty] private bool _hasResult;
    [ObservableProperty] private string _resultTitle = "";
    [ObservableProperty] private string _resultSummary = "";
    [ObservableProperty] private bool _resultIsDemo;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public string QuestionLengthText => $"{Question.Length}/500";

    public AssistantViewModel(IAssistantService assistant, IPlayerService players,
        IAppSettingService appSettings, ISpeechService speech, INavigationService nav,
        IDialogService dialogs, ISessionService session)
    {
        _assistant = assistant;
        _players = players;
        _appSettings = appSettings;
        _speech = speech;
        _nav = nav;
        _dialogs = dialogs;
        _session = session;
        Title = "Assistant IA";
    }

    public override async Task InitializeAsync(object? parameter)
    {
        var role = _session.CurrentUser?.Role ?? UserRole.Scout;
        BuildTemplates(role);
        try
        {
            PlayerOptions.Clear();
            if (SquadRoles.Contains(role))
                PlayerOptions.Add(new AssistantPlayerChoice(null, "Effectif (tous les joueurs)"));
            foreach (var player in await _players.GetListAsync(new PlayerFilter()))
                PlayerOptions.Add(new AssistantPlayerChoice(player.Id, player.FullName));
            SelectedPlayer = PlayerOptions.FirstOrDefault();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }

        await ReloadHistoryAsync();
    }

    private void BuildTemplates(UserRole role)
    {
        TemplateOptions.Clear();
        void Add(string key, string label) => TemplateOptions.Add(new AssistantTemplateChoice(key, label));

        switch (role)
        {
            case UserRole.FitnessCoach:
                Add("seance_physique", "Plan de séance physique");
                Add("charge_recuperation", "Charge et récupération");
                break;
            case UserRole.Doctor:
                Add("synthese_risque", "Synthèse de risque");
                break;
            case UserRole.President or UserRole.VicePresident:
                Add("synthese_effectif", "Synthèse de l'effectif");
                break;
            case UserRole.Analyst or UserRole.Scout:
                Add("points_observation", "Points à observer");
                break;
            case UserRole.HeadCoach:
                Add("synthese_globale", "Synthèse globale");
                Add("axes_amelioration", "Axes d'amélioration");
                break;
            case UserRole.Admin:
                Add("synthese_globale", "Synthèse globale");
                Add("synthese_effectif", "Synthèse de l'effectif");
                Add("axes_amelioration", "Axes d'amélioration");
                break;
            default:
                Add("axes_amelioration", "Axes d'amélioration");
                break;
        }
        Add("question_libre", "Question libre");
        SelectedTemplate = TemplateOptions.FirstOrDefault();
    }

    partial void OnQuestionChanged(string value) => OnPropertyChanged(nameof(QuestionLengthText));

    partial void OnSelectedSessionChanged(AssistantSessionRow? value) => DisplayAdvice(value?.Info);

    private async Task ReloadHistoryAsync(Guid? selectId = null)
    {
        try
        {
            var rows = await _assistant.ListForUserAsync();
            Sessions.Clear();
            foreach (var info in rows)
            {
                var label = TemplateOptions.FirstOrDefault(t => t.Key == info.TemplateKey)?.Label
                            ?? info.TemplateKey;
                Sessions.Add(new AssistantSessionRow(info, label));
            }
            SelectedSession = Sessions.FirstOrDefault(s => s.Info.Id == selectId) ?? Sessions.FirstOrDefault();
        }
        catch { Sessions.Clear(); }
    }

    private void DisplayAdvice(AssistantSessionInfo? info)
    {
        Recommendations.Clear();
        Cautions.Clear();
        var advice = info?.Advice;
        HasResult = advice != null;
        ResultIsDemo = info?.IsDemo ?? false;
        ResultTitle = advice?.Title ?? "";
        ResultSummary = advice?.Summary ?? "";
        if (advice == null) return;

        foreach (var rec in advice.Recommendations)
            Recommendations.Add(new AssistantRecommendationRow(rec.Title, rec.Detail, rec.Priority));
        foreach (var caution in advice.Cautions) Cautions.Add(caution);
    }

    private Guid CurrentUserId => _session.CurrentUser?.Id ?? Guid.Empty;

    [RelayCommand]
    private async Task GenerateAsync()
    {
        if (IsGenerating) return;
        ErrorMessage = "";
        StatusMessage = "";

        // Confidentialite par fournisseur (aucun dialogue en mode demonstration)
        var demo = CurrentUserId != Guid.Empty &&
                   await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.DemoMode) == "true";
        if (!demo)
        {
            var providerRaw = await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.Provider);
            var provider = Enum.TryParse<AiProvider>(providerRaw, true, out var parsed)
                ? parsed : AiProvider.Anthropic;
            var accepted = CurrentUserId != Guid.Empty && (
                await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.PrivacyKey(provider)) == "true" ||
                (provider == AiProvider.Anthropic &&
                 await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.PrivacyAccepted) == "true"));
            if (!accepted)
            {
                var name = AiSettingKeys.ProviderDisplayName(provider);
                if (!await _dialogs.ShowDialogAsync<AiPrivacyDialogViewModel>(name)) return;
                await _assistant.AcceptPrivacyAsync(provider);
            }
        }

        _generationCts?.Cancel();
        _generationCts = new CancellationTokenSource();
        IsGenerating = true;
        GenerationStepText = "Préparation de la demande…";
        try
        {
            var progress = new Progress<string>(step => GenerationStepText = step);
            var info = await _assistant.GenerateAsync(new AssistantRequest(
                SelectedPlayer?.Id, SelectedTemplate?.Key ?? "question_libre", Question),
                progress, _generationCts.Token);
            await ReloadHistoryAsync(info.Id);
            StatusMessage = "Conseil généré. Pensez à le valider avant tout usage.";
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Génération annulée.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsGenerating = false;
            _generationCts = null;
        }
    }

    [RelayCommand]
    private void CancelGeneration() => _generationCts?.Cancel();

    [RelayCommand]
    private async Task DeleteSessionAsync()
    {
        if (SelectedSession == null) return;
        if (!_dialogs.Confirm("Supprimer cette session d'assistant ?")) return;
        try
        {
            ErrorMessage = "";
            await _assistant.DeleteAsync(SelectedSession.Info.Id);
            await ReloadHistoryAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task ListenAsync()
    {
        var advice = SelectedSession?.Info.Advice;
        if (advice == null)
        {
            ErrorMessage = "Aucun conseil à écouter.";
            return;
        }
        if (!_speech.HasFrenchVoice)
        {
            _dialogs.ShowMessage("Lecture vocale",
                "Aucune voix française installée. Ouvrez Paramètres Windows > Heure et langue > Voix pour en ajouter une.");
            return;
        }

        var text = new StringBuilder();
        text.Append("Suggestion générée par IA, à valider par le staff. ");
        if (ResultIsDemo) text.Append("Démonstration, contenu fictif. ");
        if (!string.IsNullOrWhiteSpace(advice.Title)) text.Append(advice.Title).Append(". ");
        text.Append(advice.Summary).Append(' ');
        foreach (var rec in advice.Recommendations)
            text.Append(rec.Title).Append(" : ").Append(rec.Detail).Append(' ');
        foreach (var caution in advice.Cautions)
            text.Append("Attention : ").Append(caution).Append(' ');

        await _speech.SpeakAsync([new SpeechSegment("Summary", SpokenTextBuilder.Sanitize(text.ToString()))]);
    }

    [RelayCommand]
    private void CopyAdvice()
    {
        var advice = SelectedSession?.Info.Advice;
        if (advice == null)
        {
            ErrorMessage = "Aucun conseil à copier.";
            return;
        }
        try
        {
            var text = new StringBuilder();
            text.AppendLine(advice.Title);
            text.AppendLine(advice.Summary);
            foreach (var rec in advice.Recommendations)
                text.AppendLine($"- [{rec.Priority}] {rec.Title} : {rec.Detail}");
            foreach (var caution in advice.Cautions)
                text.AppendLine($"Attention : {caution}");
            System.Windows.Clipboard.SetText(text.ToString().TrimEnd());
            StatusMessage = "Conseil copié dans le presse-papiers.";
        }
        catch (Exception ex) { ErrorMessage = "Copie impossible : " + ex.Message; }
    }

    // Ouvre l'ecran d'envoi existant pre-rempli : rien n'est envoye avant relecture
    [RelayCommand]
    private void SendToPlayers()
    {
        var advice = SelectedSession?.Info.Advice;
        if (advice == null)
        {
            ErrorMessage = "Aucun conseil à envoyer.";
            return;
        }

        var title = advice.Title.Length > 80 ? advice.Title[..77] + "..." : advice.Title;
        if (string.IsNullOrWhiteSpace(title)) title = "Conseil du staff";
        var body = new StringBuilder();
        body.AppendLine(advice.Summary);
        foreach (var rec in advice.Recommendations)
            body.AppendLine($"• {rec.Title} : {rec.Detail}");
        var text = body.ToString().TrimEnd();
        if (text.Length > 500) text = text[..497] + "...";

        _nav.NavigateTo<SendNotificationViewModel>(new NotificationComposePreset(title, text));
    }
}
