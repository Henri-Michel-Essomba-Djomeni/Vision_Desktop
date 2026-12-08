using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class WeightRow : ObservableObject
{
    public WeightRow(AttributeKey attribute, string label, double value)
    {
        Attribute = attribute;
        Label = label;
        Value = value;
    }

    public AttributeKey Attribute { get; }
    public string Label { get; }

    [ObservableProperty] private double _value;
}

public partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly IAuthService _auth;
    private readonly ISessionService _session;
    private readonly IDialogService _dialogs;
    private readonly ISecretStore _secrets;
    private readonly ITelegramBotClient _telegram;
    private readonly IAppSettingService _appSettings;
    private readonly IAiClientFactory _aiFactory;
    private readonly IYouTubeAuthService _youTubeAuth;
    private readonly IDataBackupService _backup;
    private readonly IFileDialogService _files;
    private CancellationTokenSource? _youTubeConnectCts;
    private ScoringConfig _config = new();
    private bool _loading = true;
    private bool _loadingAi;

    public SettingsViewModel(ISettingsService settings, IAuthService auth, ISessionService session,
        IDialogService dialogs, ISecretStore secrets, ITelegramBotClient telegram,
        IAppSettingService appSettings, IAiClientFactory aiFactory, IYouTubeAuthService youTubeAuth,
        IDataBackupService backup, IFileDialogService files)
    {
        _settings = settings;
        _auth = auth;
        _session = session;
        _dialogs = dialogs;
        _secrets = secrets;
        _telegram = telegram;
        _appSettings = appSettings;
        _aiFactory = aiFactory;
        _youTubeAuth = youTubeAuth;
        _backup = backup;
        _files = files;
        Title = "Paramètres";
    }

    [ObservableProperty] private Option<Position>? _positionOption;
    [ObservableProperty] private double _weightCurrent;
    [ObservableProperty] private double _weightPotential;
    [ObservableProperty] private double _weightPerformance;
    [ObservableProperty] private string _talentWeightSumText = "1,00 / 1,00";
    [ObservableProperty] private bool _talentWeightsValid = true;

    [ObservableProperty] private int _youngMaxAge;
    [ObservableProperty] private int _eliteMinAge;
    [ObservableProperty] private double _gemMinPotential;
    [ObservableProperty] private double _gemMinScore;
    [ObservableProperty] private double _eliteMinScore;
    [ObservableProperty] private double _risingMinPotential;
    [ObservableProperty] private double _starterMinScore;
    [ObservableProperty] private double _rotationMinScore;
    [ObservableProperty] private double _minConfidence;
    [ObservableProperty] private double _injuryModerateThreshold;
    [ObservableProperty] private double _injuryHighThreshold;

    [ObservableProperty] private string _oldPassword = "";
    [ObservableProperty] private string _newPassword = "";
    [ObservableProperty] private string _confirmPassword = "";
    [ObservableProperty] private string _accountText = "";

    // Onglet Integrations (reserve aux administrateurs)
    [ObservableProperty] private bool _isAdmin;
    [ObservableProperty] private bool _telegramConfigured;
    [ObservableProperty] private string _telegramStatusText = "Non configuré";
    [ObservableProperty] private string _telegramBotText = "Aucun bot vérifié.";
    [ObservableProperty] private string _telegramMessage = "";
    [ObservableProperty] private MessageLevel _telegramMessageLevel = MessageLevel.Info;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TelegramHasError))] private string _telegramError = "";
    [ObservableProperty] private bool _telegramBusy;

    public bool TelegramHasError => !string.IsNullOrEmpty(TelegramError);

    // Assistant IA (analyse video) : cle DPAPI, modele et demonstration par utilisateur
    [ObservableProperty] private bool _anthropicConfigured;
    [ObservableProperty] private string _anthropicStatusText = "Non configurée";
    [ObservableProperty] private bool _geminiConfigured;
    [ObservableProperty] private string _geminiStatusText = "Non configurée";
    [ObservableProperty] private string _anthropicModelText = AiSettingKeys.DefaultModel;
    [ObservableProperty] private string _geminiModelText = AiSettingKeys.DefaultGeminiModel;
    [ObservableProperty] private bool _aiUseAnthropic = true;
    [ObservableProperty] private bool _aiFallbackEnabled;
    [ObservableProperty] private string _aiFrameIntervalText = "4";
    [ObservableProperty] private bool _aiDemoMode;
    [ObservableProperty] private string _aiMessage = "";
    [ObservableProperty] private MessageLevel _aiMessageLevel = MessageLevel.Info;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AiHasError))] private string _aiError = "";
    [ObservableProperty] private bool _aiBusy;

    public bool AiHasError => !string.IsNullOrEmpty(AiError);

    // YouTube : identifiants OAuth DPAPI, connexion par navigateur (PKCE)
    [ObservableProperty] private bool _youTubeConfigured;
    [ObservableProperty] private bool _youTubeConnected;
    [ObservableProperty] private string _youTubeStatusText = "Non configuré";
    [ObservableProperty] private string _youTubeChannelName = "";
    [ObservableProperty] private string _youTubeMessage = "";
    [ObservableProperty] private MessageLevel _youTubeMessageLevel = MessageLevel.Info;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(YouTubeHasError))] private string _youTubeError = "";
    [ObservableProperty] private bool _youTubeBusy;
    [ObservableProperty] private string _youTubeStepText = "";

    public bool YouTubeHasError => !string.IsNullOrEmpty(YouTubeError);

    // Radio Gemini : inverse de AiUseAnthropic (groupe de boutons radio)
    public bool AiUseGemini
    {
        get => !AiUseAnthropic;
        set => AiUseAnthropic = !value;
    }

    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private string _statusText = "";

    public ObservableCollection<Option<Position>> Positions { get; } = new();
    public ObservableCollection<WeightRow> Weights { get; } = new();
    public string AccountName => _session.CurrentUser?.DisplayName ?? "Invité";

    public override async Task InitializeAsync(object? parameter)
    {
        _loading = true;
        _config = await _settings.GetConfigAsync();
        Positions.Clear();
        foreach (var position in Enum.GetValues<Position>())
            Positions.Add(new Option<Position>(Labels.Position(position), position));
        PositionOption = Positions.FirstOrDefault();
        CopyConfigToProperties();
        _loading = false;
        BuildWeights();
        AccountText = $"Connecté en tant que {AccountName} ({(_session.CurrentUser?.Role == UserRole.Admin ? "administrateur" : "scout")}).";
        IsAdmin = _session.CurrentUser?.Role == UserRole.Admin;
        ErrorText = "";
        StatusText = "";
        await LoadTelegramStatusAsync();
        await LoadAiSettingsAsync();
        await LoadYouTubeStatusAsync();
    }

    // Statut du bot Telegram : jeton present ou non, sans jamais afficher le jeton
    private async Task LoadTelegramStatusAsync()
    {
        try
        {
            TelegramConfigured = await _secrets.ContainsAsync(SecretKeys.TelegramBotToken);
            TelegramStatusText = TelegramConfigured ? "Connecté" : "Non configuré";
            if (!TelegramConfigured) TelegramBotText = "Aucun bot vérifié.";
        }
        catch (Exception ex)
        {
            TelegramConfigured = false;
            TelegramStatusText = "Non configuré";
            TelegramError = TelegramRedaction.Redact(ex.Message);
        }
    }

    // Enregistre le jeton saisi dans le PasswordBox (jamais expose ni journalise)
    public async Task SaveTelegramTokenAsync(string token)
    {
        TelegramError = "";
        TelegramMessage = "";
        if (string.IsNullOrWhiteSpace(token))
        {
            TelegramError = "Saisissez le jeton du bot Telegram.";
            return;
        }

        try
        {
            TelegramBusy = true;
            await _secrets.SetAsync(SecretKeys.TelegramBotToken, token.Trim());
            await LoadTelegramStatusAsync();
            TelegramMessageLevel = MessageLevel.Success;
            TelegramMessage = "Jeton enregistré. Testez la connexion pour vérifier le bot.";
        }
        catch (Exception ex)
        {
            TelegramError = TelegramRedaction.Redact(ex.Message);
        }
        finally { TelegramBusy = false; }
    }

    [RelayCommand]
    private async Task TestTelegramAsync()
    {
        TelegramError = "";
        TelegramMessage = "";
        try
        {
            TelegramBusy = true;
            if (!await _secrets.ContainsAsync(SecretKeys.TelegramBotToken))
            {
                TelegramMessageLevel = MessageLevel.Info;
                TelegramMessage = "Aucun jeton enregistré. Renseignez le jeton du bot avant de tester.";
                return;
            }

            var info = await _telegram.GetMeAsync();
            TelegramBotText = $"Bot connecté : {info.DisplayName}";
            TelegramConfigured = true;
            TelegramStatusText = "Connecté";
            TelegramMessageLevel = MessageLevel.Success;
            TelegramMessage = "Connexion au bot réussie.";
        }
        catch (Exception ex)
        {
            TelegramError = TelegramRedaction.Redact(ex.Message);
            TelegramConfigured = false;
            TelegramStatusText = "Non configuré";
        }
        finally { TelegramBusy = false; }
    }

    [RelayCommand]
    private async Task RemoveTelegramAsync()
    {
        if (!_dialogs.Confirm("Supprimer le jeton du bot Telegram ?")) return;
        TelegramError = "";
        TelegramMessage = "";
        try
        {
            TelegramBusy = true;
            await _secrets.RemoveAsync(SecretKeys.TelegramBotToken);
            TelegramBotText = "Aucun bot vérifié.";
            await LoadTelegramStatusAsync();
            TelegramMessageLevel = MessageLevel.Success;
            TelegramMessage = "Jeton supprimé.";
        }
        catch (Exception ex)
        {
            TelegramError = TelegramRedaction.Redact(ex.Message);
        }
        finally { TelegramBusy = false; }
    }

    // ===== Assistant IA =====

    private Guid CurrentUserId => _session.CurrentUser?.Id ?? Guid.Empty;

    private async Task LoadAiSettingsAsync()
    {
        try
        {
            AnthropicConfigured = await _secrets.ContainsAsync(SecretKeys.AnthropicApiKey);
            AnthropicStatusText = AnthropicConfigured ? "Configurée" : "Non configurée";
            GeminiConfigured = await _secrets.ContainsAsync(SecretKeys.GeminiApiKey);
            GeminiStatusText = GeminiConfigured ? "Configurée" : "Non configurée";
            if (CurrentUserId == Guid.Empty) return;

            var anthropicModel = await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.AnthropicModel)
                                 ?? await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.Model);
            AnthropicModelText = string.IsNullOrWhiteSpace(anthropicModel)
                ? AiSettingKeys.DefaultModel : anthropicModel;
            var geminiModel = await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.GeminiModel);
            GeminiModelText = string.IsNullOrWhiteSpace(geminiModel)
                ? AiSettingKeys.DefaultGeminiModel : geminiModel;
            var interval = await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.FrameIntervalSec);
            AiFrameIntervalText = string.IsNullOrWhiteSpace(interval) ? "4" : interval;

            _loadingAi = true;
            AiDemoMode = await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.DemoMode) == "true";
            AiFallbackEnabled = await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.FallbackEnabled) == "true";
            AiUseAnthropic = await _appSettings.GetAsync(CurrentUserId, AiSettingKeys.Provider) != "Gemini";
            _loadingAi = false;
        }
        catch (Exception ex)
        {
            AiError = await RedactAiAsync(ex.Message);
        }
    }

    // Les cles saisies dans les PasswordBox sont stockees chiffrees, jamais reaffichee
    public Task SaveAnthropicKeyAsync(string apiKey) => SaveAiKeyAsync(AiProvider.Anthropic, apiKey);

    public Task SaveGeminiKeyAsync(string apiKey) => SaveAiKeyAsync(AiProvider.Gemini, apiKey);

    private async Task SaveAiKeyAsync(AiProvider provider, string apiKey)
    {
        AiError = "";
        AiMessage = "";
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            AiError = "Saisissez la clé API du fournisseur choisi.";
            return;
        }
        try
        {
            AiBusy = true;
            await _secrets.SetAsync(_aiFactory.SecretKeyFor(provider), apiKey.Trim());
            await LoadAiSettingsAsync();
            AiMessageLevel = MessageLevel.Success;
            AiMessage = "Clé enregistrée. Testez la connexion pour la vérifier.";
        }
        catch (Exception ex) { AiError = await RedactAiAsync(ex.Message); }
        finally { AiBusy = false; }
    }

    [RelayCommand]
    private async Task SaveAiSettingsAsync()
    {
        AiError = "";
        AiMessage = "";
        if (CurrentUserId == Guid.Empty)
        {
            AiError = "Aucun utilisateur connecté.";
            return;
        }
        if (!TryParseInterval(AiFrameIntervalText, out var interval))
        {
            AiError = "Intervalle d'images invalide : saisissez un nombre de secondes entre 1 et 60.";
            return;
        }
        try
        {
            AiBusy = true;
            AnthropicModelText = string.IsNullOrWhiteSpace(AnthropicModelText)
                ? AiSettingKeys.DefaultModel : AnthropicModelText.Trim();
            GeminiModelText = string.IsNullOrWhiteSpace(GeminiModelText)
                ? AiSettingKeys.DefaultGeminiModel : GeminiModelText.Trim();
            await _appSettings.SetAsync(CurrentUserId, AiSettingKeys.AnthropicModel, AnthropicModelText);
            await _appSettings.SetAsync(CurrentUserId, AiSettingKeys.GeminiModel, GeminiModelText);
            await _appSettings.SetAsync(CurrentUserId, AiSettingKeys.FrameIntervalSec,
                interval.ToString(System.Globalization.CultureInfo.InvariantCulture));
            AiMessageLevel = MessageLevel.Success;
            AiMessage = "Réglages IA enregistrés.";
        }
        catch (Exception ex) { AiError = await RedactAiAsync(ex.Message); }
        finally { AiBusy = false; }
    }

    [RelayCommand]
    private Task TestAnthropicAsync() => TestAiProviderAsync(AiProvider.Anthropic);

    [RelayCommand]
    private Task TestGeminiAsync() => TestAiProviderAsync(AiProvider.Gemini);

    private async Task TestAiProviderAsync(AiProvider provider)
    {
        AiError = "";
        AiMessage = "";
        try
        {
            AiBusy = true;
            if (!await _secrets.ContainsAsync(_aiFactory.SecretKeyFor(provider)))
            {
                AiMessageLevel = MessageLevel.Info;
                AiMessage = "Aucune clé API enregistrée pour ce fournisseur. Renseignez la clé avant de tester.";
                return;
            }
            var model = provider == AiProvider.Gemini
                ? (string.IsNullOrWhiteSpace(GeminiModelText) ? AiSettingKeys.DefaultGeminiModel : GeminiModelText.Trim())
                : (string.IsNullOrWhiteSpace(AnthropicModelText) ? AiSettingKeys.DefaultModel : AnthropicModelText.Trim());
            var response = await _aiFactory.GetClient(provider).TestAsync(model);
            AiMessageLevel = MessageLevel.Success;
            AiMessage = $"Connexion réussie : {response}";
        }
        catch (Exception ex) { AiError = await RedactAiAsync(ex.Message); }
        finally { AiBusy = false; }
    }

    [RelayCommand]
    private Task RemoveAnthropicKeyAsync() => RemoveAiKeyAsync(AiProvider.Anthropic);

    [RelayCommand]
    private Task RemoveGeminiKeyAsync() => RemoveAiKeyAsync(AiProvider.Gemini);

    private async Task RemoveAiKeyAsync(AiProvider provider)
    {
        if (!_dialogs.Confirm("Supprimer la clé API de ce fournisseur ?")) return;
        AiError = "";
        AiMessage = "";
        try
        {
            AiBusy = true;
            await _secrets.RemoveAsync(_aiFactory.SecretKeyFor(provider));
            await LoadAiSettingsAsync();
            AiMessageLevel = MessageLevel.Success;
            AiMessage = "Clé supprimée.";
        }
        catch (Exception ex) { AiError = await RedactAiAsync(ex.Message); }
        finally { AiBusy = false; }
    }

    partial void OnAiUseAnthropicChanged(bool value)
    {
        OnPropertyChanged(nameof(AiUseGemini));
        if (_loadingAi || CurrentUserId == Guid.Empty) return;
        _ = _appSettings.SetAsync(CurrentUserId, AiSettingKeys.Provider,
            value ? nameof(AiProvider.Anthropic) : nameof(AiProvider.Gemini));
    }

    partial void OnAiFallbackEnabledChanged(bool value)
    {
        if (_loadingAi || CurrentUserId == Guid.Empty) return;
        _ = _appSettings.SetAsync(CurrentUserId, AiSettingKeys.FallbackEnabled, value ? "true" : "false");
    }

    partial void OnAiDemoModeChanged(bool value)
    {
        if (_loadingAi || CurrentUserId == Guid.Empty) return;
        _ = _appSettings.SetAsync(CurrentUserId, AiSettingKeys.DemoMode, value ? "true" : "false");
    }

    private static bool TryParseInterval(string text, out double value)
    {
        var ok = double.TryParse(text, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out value)
            || double.TryParse(text, System.Globalization.NumberStyles.Any,
                Labels.Culture, out value);
        return ok && value >= 1 && value <= 60;
    }

    // Defense en profondeur : la cle ne doit jamais apparaitre dans un message
    private async Task<string> RedactAiAsync(string message)
    {
        try
        {
            var key = await _secrets.GetAsync(SecretKeys.AnthropicApiKey)
                      ?? await _secrets.GetAsync(SecretKeys.GeminiApiKey);
            return string.IsNullOrEmpty(key) ? message : message.Replace(key, "***", StringComparison.Ordinal);
        }
        catch (OperationCanceledException) { throw; }
        catch { return message; }
    }

    // ===== YouTube =====

    private async Task LoadYouTubeStatusAsync()
    {
        try
        {
            YouTubeConfigured = await _youTubeAuth.IsConfiguredAsync();
            YouTubeConnected = await _youTubeAuth.IsConnectedAsync();
            var channel = await _youTubeAuth.GetChannelNameAsync();
            YouTubeChannelName = channel ?? "";
            YouTubeStatusText = YouTubeConnected
                ? $"Connecté en tant que {channel ?? "chaîne YouTube"}"
                : YouTubeConfigured ? "Configuré" : "Non configuré";
        }
        catch (Exception ex)
        {
            YouTubeStatusText = "Non configuré";
            YouTubeError = await RedactYouTubeAsync(ex.Message);
        }
    }

    // Identifiants saisis dans les PasswordBox : jamais reaffichees
    public async Task SaveYouTubeCredentialsAsync(string clientId, string clientSecret)
    {
        YouTubeError = "";
        YouTubeMessage = "";
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            YouTubeError = "Saisissez l'ID client et le secret client YouTube.";
            return;
        }
        try
        {
            YouTubeBusy = true;
            await _secrets.SetAsync(SecretKeys.YouTubeClientId, clientId.Trim());
            await _secrets.SetAsync(SecretKeys.YouTubeClientSecret, clientSecret.Trim());
            await LoadYouTubeStatusAsync();
            YouTubeMessageLevel = MessageLevel.Success;
            YouTubeMessage = "Identifiants enregistrés. Cliquez sur « Se connecter » pour autoriser l'accès.";
        }
        catch (Exception ex) { YouTubeError = await RedactYouTubeAsync(ex.Message); }
        finally { YouTubeBusy = false; }
    }

    [RelayCommand]
    private async Task ConnectYouTubeAsync()
    {
        YouTubeError = "";
        YouTubeMessage = "";
        if (!await _youTubeAuth.IsConfiguredAsync())
        {
            YouTubeMessageLevel = MessageLevel.Info;
            YouTubeMessage = "Renseignez d'abord l'ID client et le secret client, puis enregistrez-les.";
            return;
        }

        _youTubeConnectCts?.Cancel();
        _youTubeConnectCts = new CancellationTokenSource();
        YouTubeBusy = true;
        YouTubeStepText = "Ouverture du navigateur…";
        try
        {
            var progress = new Progress<string>(step => YouTubeStepText = step);
            var channel = await _youTubeAuth.ConnectAsync(progress, _youTubeConnectCts.Token);
            await LoadYouTubeStatusAsync();
            YouTubeMessageLevel = MessageLevel.Success;
            YouTubeMessage = $"Connecté en tant que {channel}.";
        }
        catch (OperationCanceledException)
        {
            YouTubeError = "Connexion annulée.";
        }
        catch (Exception ex) { YouTubeError = await RedactYouTubeAsync(ex.Message); }
        finally
        {
            YouTubeBusy = false;
            _youTubeConnectCts = null;
        }
    }

    [RelayCommand]
    private void CancelYouTubeConnect() => _youTubeConnectCts?.Cancel();

    [RelayCommand]
    private async Task DisconnectYouTubeAsync()
    {
        if (!_dialogs.Confirm("Déconnecter le canal YouTube de cette application ?")) return;
        YouTubeError = "";
        YouTubeMessage = "";
        try
        {
            YouTubeBusy = true;
            await _youTubeAuth.DisconnectAsync();
            await LoadYouTubeStatusAsync();
            YouTubeMessageLevel = MessageLevel.Success;
            YouTubeMessage = "Canal déconnecté.";
        }
        catch (Exception ex) { YouTubeError = await RedactYouTubeAsync(ex.Message); }
        finally { YouTubeBusy = false; }
    }

    private async Task<string> RedactYouTubeAsync(string message)
    {
        try
        {
            foreach (var key in new[]
                     {
                         SecretKeys.YouTubeClientSecret, SecretKeys.YouTubeRefreshToken, SecretKeys.YouTubeClientId
                     })
            {
                var secret = await _secrets.GetAsync(key);
                if (!string.IsNullOrEmpty(secret))
                    message = message.Replace(secret, "***", StringComparison.Ordinal);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { /* secrets illisibles : message propre par construction */ }
        return message;
    }

    private void CopyConfigToProperties()
    {
        WeightCurrent = _config.WeightCurrent;
        WeightPotential = _config.WeightPotential;
        WeightPerformance = _config.WeightPerformance;
        YoungMaxAge = _config.YoungMaxAge;
        EliteMinAge = _config.EliteMinAge;
        GemMinPotential = _config.GemMinPotential;
        GemMinScore = _config.GemMinScore;
        EliteMinScore = _config.EliteMinScore;
        RisingMinPotential = _config.RisingMinPotential;
        StarterMinScore = _config.StarterMinScore;
        RotationMinScore = _config.RotationMinScore;
        MinConfidence = _config.MinConfidence;
        InjuryModerateThreshold = _config.InjuryModerateThreshold;
        InjuryHighThreshold = _config.InjuryHighThreshold;
        RefreshSum();
    }

    private void BuildWeights()
    {
        Weights.Clear();
        if (PositionOption == null) return;
        var position = PositionOption.Value;
        var values = _config.Weights.TryGetValue(position, out var w)
            ? w
            : new Dictionary<AttributeKey, double>();
        foreach (var key in values.Keys.OrderBy(k => Labels.Attribute(k), StringComparer.CurrentCultureIgnoreCase))
            Weights.Add(new WeightRow(key, Labels.Attribute(key), values[key]));
    }

    partial void OnPositionOptionChanged(Option<Position>? value)
    {
        if (!_loading) BuildWeights();
    }

    partial void OnWeightCurrentChanged(double value) => RefreshSum();
    partial void OnWeightPotentialChanged(double value) => RefreshSum();
    partial void OnWeightPerformanceChanged(double value) => RefreshSum();

    private void RefreshSum()
    {
        var sum = SettingsRules.TalentWeightSum(WeightCurrent, WeightPotential, WeightPerformance);
        TalentWeightSumText = $"{sum.ToString("0.00", Labels.Culture)} / 1,00";
        TalentWeightsValid = SettingsRules.TalentWeightsAreValid(WeightCurrent, WeightPotential, WeightPerformance);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var config = _config.Clone();
        config.WeightCurrent = WeightCurrent;
        config.WeightPotential = WeightPotential;
        config.WeightPerformance = WeightPerformance;
        config.YoungMaxAge = YoungMaxAge;
        config.EliteMinAge = EliteMinAge;
        config.GemMinPotential = GemMinPotential;
        config.GemMinScore = GemMinScore;
        config.EliteMinScore = EliteMinScore;
        config.RisingMinPotential = RisingMinPotential;
        config.StarterMinScore = StarterMinScore;
        config.RotationMinScore = RotationMinScore;
        config.MinConfidence = MinConfidence;
        config.InjuryModerateThreshold = InjuryModerateThreshold;
        config.InjuryHighThreshold = InjuryHighThreshold;
        if (PositionOption != null)
            config.Weights[PositionOption.Value] = Weights.ToDictionary(w => w.Attribute, w => w.Value);

        var error = SettingsRules.Validate(config);
        if (!string.IsNullOrEmpty(error)) { ErrorText = error; StatusText = ""; return; }

        try
        {
            await _settings.SaveConfigAsync(config);
            _config = config;
            ErrorText = "";
            StatusText = "Paramètres enregistrés. Ils s'appliquent aux nouveaux calculs.";
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; StatusText = ""; }
    }

    [RelayCommand]
    private async Task ResetAsync()
    {
        if (!_dialogs.Confirm("Rétablir toutes les valeurs par défaut (pondérations, coefficients et seuils) ?")) return;
        try
        {
            await _settings.ResetToDefaultAsync();
            await InitializeAsync(null);
            StatusText = "Valeurs par défaut restaurées.";
        }
        catch (Exception ex) { ErrorText = "Réinitialisation impossible : " + ex.Message; }
    }

    [RelayCommand]
    private async Task ShowAboutAsync() => await _dialogs.ShowDialogAsync<AboutDialogViewModel>();

    // ===== Donnees : sauvegarde, restauration, reinitialisation (Admin) =====

    [ObservableProperty] private string _dataStatusMessage = "";
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(ResetDataCommand))] private string _resetConfirmationText = "";

    private bool CanResetData() =>
        string.Equals(ResetConfirmationText?.Trim(), "RÉINITIALISER", StringComparison.Ordinal);

    [RelayCommand]
    private async Task CreateBackupAsync()
    {
        var path = _files.PickSaveFile(
            $"vision-{DateTime.Now:yyyyMMdd-HHmmss}.visionbackup",
            "Sauvegarde Vision (*.visionbackup)|*.visionbackup");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            await _backup.CreateBackupAsync(path);
            DataStatusMessage = "Sauvegarde créée (les secrets ne sont pas inclus).";
            _dialogs.ShowExportResult("Sauvegarde créée", path);
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Sauvegarde", ex.Message);
        }
    }

    [RelayCommand]
    private async Task RestoreBackupAsync()
    {
        var path = _files.PickOpenFile("Sauvegarde Vision (*.visionbackup)|*.visionbackup");
        if (string.IsNullOrWhiteSpace(path)) return;
        if (!_dialogs.Confirm(
                "Restaurer cette sauvegarde ?\n\nL'état actuel sera sauvegardé automatiquement avant la restauration."))
            return;

        try
        {
            await _backup.RestoreBackupAsync(path);
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Restauration", ex.Message);
            return;
        }

        if (_dialogs.Confirm("Restauration terminée. Redémarrer l'application maintenant ?"))
            RestartApplication();
        else
            DataStatusMessage = "Restauration terminée : redémarrez l'application pour l'appliquer.";
    }

    [RelayCommand(CanExecute = nameof(CanResetData))]
    private async Task ResetDataAsync()
    {
        try
        {
            await _backup.ResetDataAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Réinitialisation", ex.Message);
            return;
        }

        ResetConfirmationText = "";
        if (_dialogs.Confirm("Données réinitialisées. Redémarrer l'application maintenant ?"))
            RestartApplication();
        else
            DataStatusMessage = "Données réinitialisées (sauvegarde automatique créée avant).";
    }

    private static void RestartApplication()
    {
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
        System.Windows.Application.Current.Shutdown();
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        var user = _session.CurrentUser;
        if (user == null) { ErrorText = "Aucun utilisateur connecté."; return; }
        if (string.IsNullOrWhiteSpace(OldPassword)) { ErrorText = "Saisissez le mot de passe actuel."; return; }
        if (NewPassword.Length < 6) { ErrorText = "Le nouveau mot de passe doit contenir au moins 6 caractères."; return; }
        if (NewPassword != ConfirmPassword) { ErrorText = "Les mots de passe ne correspondent pas."; return; }
        try
        {
            await _auth.ChangePasswordAsync(user.Id, OldPassword, NewPassword);
            OldPassword = NewPassword = ConfirmPassword = "";
            ErrorText = "";
            _dialogs.ShowMessage("Compte", "Mot de passe modifié avec succès.");
        }
        catch (Exception ex) { ErrorText = "Changement impossible : " + ex.Message; }
    }
}
