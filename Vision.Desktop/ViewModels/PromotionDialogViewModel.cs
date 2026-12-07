using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Parametre d'ouverture de l'assistant de promotion
public sealed record PromotionDialogParameter(Guid PlayerId, Guid? PreselectClipId);

// Ligne de clip selectionnable dans l'etape 1
public partial class PromotionClipRow : ObservableObject
{
    public PromotionClipRow(PromotionClipCandidate candidate)
    {
        ClipId = candidate.ClipId;
        Title = candidate.Title;
        ThumbnailPath = candidate.ThumbnailPath;
        DurationText = Mappers.FormatDuration(candidate.DurationSec);
        DateText = candidate.RecordedAt.ToString("dd/MM/yyyy");
        IsBestMoment = candidate.IsBestMoment;
        Suggested = candidate.Suggested;
    }

    public Guid ClipId { get; }
    public string Title { get; }
    public string? ThumbnailPath { get; }
    public string DurationText { get; }
    public string DateText { get; }
    public bool IsBestMoment { get; }
    public bool Suggested { get; }

    [ObservableProperty] private bool _isSelected;
}

// Assistant de promotion en 4 etapes : clips, legende, type de sortie, apercu/generation
public partial class PromotionDialogViewModel : ViewModelBase
{
    private readonly IPromotionService _promotion;
    private readonly IPlayerService _players;
    private readonly IAiClientFactory _aiFactory;
    private readonly IRadarImageService _radar;
    private readonly PlayerCardRenderer _cardRenderer;
    private readonly ISessionService _session;
    private readonly IAppSettingService _appSettings;
    private readonly IYouTubeAuthService _youTubeAuth;

    private Guid _playerId;
    private string _playerName = "";

    public ObservableCollection<PromotionClipRow> ClipOptions { get; } = [];

    [ObservableProperty] private int _step = 1;
    [ObservableProperty] private string _captionText = "";
    [ObservableProperty] private bool _isShowcase;
    [ObservableProperty] private bool _publicationAuthorized;
    [ObservableProperty] private string _generateHintText = "";
    [ObservableProperty] private bool _hasGenerateHint = true;
    [ObservableProperty] private bool _canImprove;
    [ObservableProperty] private bool _showResult;
    [ObservableProperty] private string _resultPath = "";
    [ObservableProperty] private string _resultUrl = "";
    [ObservableProperty] private bool _hasResultUrl;
    [ObservableProperty] private bool _canYouTube;
    [ObservableProperty] private string _youTubeChannelName = "";
    [ObservableProperty] private bool _isYouTube;
    [ObservableProperty] private string _privacyStatus = "private";
    [ObservableProperty] private string _youTubeConfirmText = "";
    [ObservableProperty] private bool _hasYouTubeConfirm;
    [ObservableProperty] private double _generationProgress;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public string CaptionLengthText => $"{CaptionText.Length} caractères";

    // Radio « Pack » : ni vitrine ni YouTube
    public bool IsPackSelected
    {
        get => !IsShowcase && !IsYouTube;
        set
        {
            if (value) { IsShowcase = false; IsYouTube = false; }
        }
    }

    // Radios de confidentialite YouTube lies a PrivacyStatus
    public bool PrivacyPrivate
    {
        get => PrivacyStatus == "private";
        set { if (value) PrivacyStatus = "private"; }
    }

    public bool PrivacyUnlisted
    {
        get => PrivacyStatus == "unlisted";
        set { if (value) PrivacyStatus = "unlisted"; }
    }

    public bool PrivacyPublic
    {
        get => PrivacyStatus == "public";
        set { if (value) PrivacyStatus = "public"; }
    }

    [ObservableProperty] private string _summaryText = "";
    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public bool IsStep3 => Step == 3;
    public bool IsStep4 => Step == 4;
    public string SelectedCountText => $"{ClipOptions.Count(c => c.IsSelected)} clip(s) sélectionné(s) (3 maximum)";

    public PromotionDialogViewModel(IPromotionService promotion, IPlayerService players,
        IAiClientFactory aiFactory, IRadarImageService radar, PlayerCardRenderer cardRenderer,
        ISessionService session, IAppSettingService appSettings, IYouTubeAuthService youTubeAuth)
    {
        _promotion = promotion;
        _players = players;
        _aiFactory = aiFactory;
        _radar = radar;
        _cardRenderer = cardRenderer;
        _session = session;
        _appSettings = appSettings;
        _youTubeAuth = youTubeAuth;
        Title = "Promouvoir le joueur";
    }

    public override async Task InitializeAsync(object? parameter)
    {
        var preselect = parameter switch
        {
            PromotionDialogParameter p => p.PreselectClipId,
            Guid id => (Guid?)id,
            _ => null
        };
        _playerId = parameter switch
        {
            PromotionDialogParameter p => p.PlayerId,
            Guid id => id,
            _ => Guid.Empty
        };
        if (_playerId == Guid.Empty) return;

        try
        {
            var userId = _session.CurrentUser?.Id ?? Guid.Empty;
            var demo = userId != Guid.Empty && await GetSettingAsync(userId, AiSettingKeys.DemoMode) == "true";
            CanImprove = demo || await _aiFactory.ResolveAsync() != null;
            CanYouTube = await _youTubeAuth.IsConnectedAsync();
            if (CanYouTube)
                YouTubeChannelName = await _youTubeAuth.GetChannelNameAsync() ?? "votre chaîne YouTube";

            foreach (var candidate in await _promotion.ListCandidateClipsAsync(_playerId))
            {
                var row = new PromotionClipRow(candidate)
                {
                    IsSelected = candidate.Suggested || candidate.ClipId == preselect
                };
                row.PropertyChanged += OnClipRowChanged;
                ClipOptions.Add(row);
            }
            if (preselect.HasValue && ClipOptions.Any(c => c.ClipId == preselect.Value))
            {
                foreach (var row in ClipOptions)
                    row.IsSelected = row.ClipId == preselect.Value;
            }
            EnforceMaxClips();
            RefreshGenerateState();

            CaptionText = await _promotion.BuildCaptionAsync(_playerId);
            var profile = await _players.GetProfileAsync(_playerId);
            _playerName = profile?.Player.FullName ?? "";
            if (!string.IsNullOrEmpty(_playerName))
                Title = $"Promouvoir — {_playerName}";
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    private async Task<string?> GetSettingAsync(Guid userId, string key) =>
        await _appSettings.GetAsync(userId, key);

    private void OnClipRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PromotionClipRow.IsSelected)) return;
        EnforceMaxClips();
        OnPropertyChanged(nameof(SelectedCountText));
        RefreshGenerateState();
    }

    private void EnforceMaxClips()
    {
        var selected = ClipOptions.Where(c => c.IsSelected).ToList();
        if (selected.Count > 3)
        {
            selected.Last().IsSelected = false;
            ErrorMessage = "Trois clips maximum par promotion.";
        }
    }

    partial void OnStepChanged(int value)
    {
        OnPropertyChanged(nameof(IsStep1));
        OnPropertyChanged(nameof(IsStep2));
        OnPropertyChanged(nameof(IsStep3));
        OnPropertyChanged(nameof(IsStep4));
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        var count = ClipOptions.Count(c => c.IsSelected);
        var type = IsYouTube ? "YouTube" : IsShowcase ? "Vitrine HTML" : "Pack de promotion";
        SummaryText = $"{count} clip(s) sélectionné(s) · {type} · légende de {CaptionText.Length} caractères.";

        var privacyLabel = PrivacyStatus switch
        {
            "unlisted" => "Non répertorié",
            "public" => "Public",
            _ => "Privé"
        };
        HasYouTubeConfirm = IsYouTube;
        YouTubeConfirmText = IsYouTube
            ? $"Cette vidéo sera envoyée sur la chaîne {YouTubeChannelName} en mode {privacyLabel}."
            : "";
    }

    partial void OnCaptionTextChanged(string value)
    {
        OnPropertyChanged(nameof(CaptionLengthText));
        RefreshGenerateState();
    }

    partial void OnPublicationAuthorizedChanged(bool value) => RefreshGenerateState();

    partial void OnIsShowcaseChanged(bool value)
    {
        if (value) IsYouTube = false;
        OnPropertyChanged(nameof(IsPackSelected));
        RefreshGenerateState();
        RefreshSummary();
    }

    partial void OnIsYouTubeChanged(bool value)
    {
        if (value) IsShowcase = false;
        OnPropertyChanged(nameof(IsPackSelected));
        RefreshGenerateState();
        RefreshSummary();
    }

    partial void OnPrivacyStatusChanged(string value)
    {
        OnPropertyChanged(nameof(PrivacyPrivate));
        OnPropertyChanged(nameof(PrivacyUnlisted));
        OnPropertyChanged(nameof(PrivacyPublic));
        RefreshSummary();
    }

    private void RefreshGenerateState()
    {
        var missing = new List<string>();
        if (ClipOptions.Count(c => c.IsSelected) == 0) missing.Add("sélectionnez au moins un clip");
        if (IsYouTube && ClipOptions.Count(c => c.IsSelected) > 1) missing.Add("sélectionnez un seul clip pour YouTube");
        if (string.IsNullOrWhiteSpace(CaptionText)) missing.Add("saisissez une légende");
        if (!PublicationAuthorized) missing.Add("cochez l'autorisation de publier");

        HasGenerateHint = missing.Count > 0;
        GenerateHintText = missing.Count == 0
            ? ""
            : "Pour générer : " + string.Join(", ", missing) + ".";
        GenerateCommand.NotifyCanExecuteChanged();
        RefreshSummary();
    }

    private bool CanGenerate() =>
        !IsBusy && ClipOptions.Any(c => c.IsSelected) &&
        !(IsYouTube && ClipOptions.Count(c => c.IsSelected) != 1) &&
        !string.IsNullOrWhiteSpace(CaptionText) && PublicationAuthorized;

    [RelayCommand]
    private void NextStep() => Step = Math.Min(4, Step + 1);

    [RelayCommand]
    private void PreviousStep() => Step = Math.Max(1, Step - 1);

    [RelayCommand]
    private async Task ImproveCaptionAsync()
    {
        ErrorMessage = "";
        try
        {
            CaptionText = await _promotion.ImproveCaptionAsync(_playerId);
            StatusMessage = "Légende améliorée. Relisez-la avant de générer.";
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private async Task GenerateAsync()
    {
        ErrorMessage = "";
        StatusMessage = "";
        try
        {
            IsBusy = true;
            GenerationProgress = 0;
            var profile = await _players.GetProfileAsync(_playerId);
            byte[]? cardPng = null;
            if (profile != null)
            {
                var axes = RadarProfile.Axes(profile.Player.PrimaryPosition);
                var series = new List<RadarSeries>
                {
                    new()
                    {
                        Name = profile.Player.FullName, ColorHex = "#38BDF8",
                        Values = RadarProfile.Values(profile.Attributes, profile.Player.PrimaryPosition)
                    }
                };
                var radarPng = axes.Count > 0 ? _radar.RenderPng(axes, series) : null;
                cardPng = _cardRenderer.Render(profile, radarPng);
            }

            var progress = new Progress<double>(value => GenerationProgress = value);
            var platform = IsYouTube ? SocialPlatform.YouTube
                : IsShowcase ? SocialPlatform.Showcase : SocialPlatform.Pack;
            var result = await _promotion.GenerateAsync(new PromotionGenerateRequest(
                _playerId,
                ClipOptions.Where(c => c.IsSelected).Select(c => c.ClipId).ToList(),
                CaptionText,
                platform,
                PublicationAuthorized,
                cardPng,
                PrivacyStatus), progress);
            ResultPath = result.OutputPath;
            ResultUrl = result.Post.ExternalUrl ?? "";
            HasResultUrl = !string.IsNullOrWhiteSpace(ResultUrl);
            ShowResult = true;
            StatusMessage = "Promotion générée.";
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (string.IsNullOrWhiteSpace(ResultPath)) return;
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{ResultPath}\"") { UseShellExecute = true }); }
        catch (Exception ex) { ErrorMessage = "Ouverture du dossier impossible : " + ex.Message; }
    }

    [RelayCommand]
    private void CopyCaption()
    {
        try
        {
            System.Windows.Clipboard.SetText(CaptionText);
            StatusMessage = "Légende copiée dans le presse-papiers.";
        }
        catch (Exception ex) { ErrorMessage = "Copie impossible : " + ex.Message; }
    }

    [RelayCommand]
    private void OpenYouTubeStudio() => OpenUrl("https://studio.youtube.com");

    [RelayCommand]
    private void OpenResultUrl()
    {
        if (!string.IsNullOrWhiteSpace(ResultUrl)) OpenUrl(ResultUrl);
    }

    [RelayCommand]
    private void OpenFacebook() => OpenUrl("https://www.facebook.com");

    [RelayCommand]
    private void OpenWhatsApp() =>
        OpenUrl("https://wa.me/?text=" + Uri.EscapeDataString(CaptionText));

    private void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { ErrorMessage = "Ouverture du navigateur impossible : " + ex.Message; }
    }

    [RelayCommand]
    private void Close() => RequestClose(ShowResult);
}
