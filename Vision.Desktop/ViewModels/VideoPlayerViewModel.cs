using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Speech;
using Vision.Application.Video;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Ligne de marqueur affichee dans la chronologie et sur la barre de temps
public sealed record VideoMarkerRow(Guid Id, double TimeSec, VideoMarkerType Type, string? Note)
{
    public string TimeText => Mappers.FormatDuration(TimeSec);
    public string Label => Mappers.MarkerText(Type);
    public string NoteText => Note ?? "";
    public BadgeKind Kind => Mappers.MarkerKind(Type);
}

// Compteur d'un type de marqueur dans le panneau de statistiques
public sealed record VideoTypeCountRow(string Label, int Count, BadgeKind Kind);

// Carte d'une competence de l'analyse IA (anneau de score + observations)
public sealed record AiSkillRow(string Title, AiSkillAnalysis Skill)
{
    public int? Score => Skill.Score;
    public double ScoreValue => Skill.Score ?? 0;
    public bool HasScore => Skill.Score.HasValue;
    public string ConfidenceText => Skill.Confidence.HasValue
        ? $"{Skill.Confidence.Value.ToString("P0", Labels.Culture)} de confiance"
        : "Confiance non précisée";
    public IReadOnlyList<string> Observations => Skill.Observations;
}

// Moment cle propose par l'IA, cliquable pour sauter dans le lecteur
public sealed record AiKeyMomentRow(double TimeSec, string Description)
{
    public string TimeText => Mappers.FormatDuration(TimeSec);
}

// Ligne d'historique d'une analyse enregistree pour le clip
public sealed record VideoAnalysisRow(VideoAnalysisInfo Info)
{
    public string Label =>
        $"{Info.GeneratedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", Labels.Culture)} · {Info.Model}";
    public string StatusText => Info.Status switch
    {
        VideoAnalysisStatus.Done => "Terminée",
        VideoAnalysisStatus.Failed => "Échec",
        _ => "En cours"
    };
    public bool IsDemo => Info.IsDemo;
}

public partial class VideoPlayerViewModel : ViewModelBase
{
    private static readonly CultureInfo Fr = Labels.Culture;

    private readonly IVideoService _videos;
    private readonly IVideoStatsCalculator _statsCalculator;
    private readonly INavigationService _nav;
    private readonly IDialogService _dialogs;
    private readonly IVideoAnalysisService _analyses;
    private readonly IAppSettingService _appSettings;
    private readonly ISpeechService _speech;
    private readonly ISessionService _session;

    private Guid _clipId;
    private Guid _playerId;
    private CancellationTokenSource? _operationCts;
    private CancellationTokenSource? _analysisCts;

    public ObservableCollection<VideoMarkerRow> Markers { get; } = [];
    public ObservableCollection<VideoTypeCountRow> TypeCounts { get; } = [];
    public ObservableCollection<VideoListItem> CompareClips { get; } = [];

    [ObservableProperty] private bool _hasMarkers;

    // Evenements vers la vue (MediaElement) : lecture/pause et saut a une position
    public event EventHandler<bool>? PlaybackRequested;
    public event EventHandler<double>? SeekRequested;
    public event EventHandler? MarkersChanged;

    [ObservableProperty] private string _clipTitle = "";
    [ObservableProperty] private string _playerName = "";
    [ObservableProperty] private Uri? _mediaSource;
    [ObservableProperty] private bool _isBestMoment;
    // Clip visible dans l'espace du joueur (bascule reservee au staff)
    [ObservableProperty] private bool _visibleToPlayer;
    [ObservableProperty] private bool _canManageVisibility;
    [ObservableProperty] private double _durationSec;
    [ObservableProperty] private double _currentPositionSec;
    [ObservableProperty] private string _currentPositionText = "00:00";
    [ObservableProperty] private string _durationText = "00:00";
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private double _speed = 1.0;
    [ObservableProperty] private string _markerNoteText = "";
    [ObservableProperty] private VideoMarkerRow? _selectedMarker;
    [ObservableProperty] private string _markerNoteEdit = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private string _ratioText = "";
    [ObservableProperty] private string _positiveShareText = "";
    [ObservableProperty] private string _cutStartText = "00:00";
    [ObservableProperty] private string _cutEndText = "00:00";
    [ObservableProperty] private double _operationProgress;
    [ObservableProperty] private bool _isOperationRunning;
    [ObservableProperty] private bool _showConvert;
    [ObservableProperty] private VideoListItem? _selectedCompareClip;
    [ObservableProperty] private Uri? _compareSource;
    [ObservableProperty] private bool _isCompareVisible;
    [ObservableProperty] private bool _canPromote;

    // Analyse IA du clip (historique et resultat affiche)
    public ObservableCollection<VideoAnalysisRow> Analyses { get; } = [];
    public ObservableCollection<AiSkillRow> AnalysisSkills { get; } = [];
    public ObservableCollection<string> AnalysisStrengths { get; } = [];
    public ObservableCollection<string> AnalysisImprovements { get; } = [];
    public ObservableCollection<string> AnalysisCaveats { get; } = [];
    public ObservableCollection<AiKeyMomentRow> AnalysisMoments { get; } = [];

    [ObservableProperty] private VideoAnalysisRow? _selectedAnalysis;
    [ObservableProperty] private bool _canRunAnalysis;
    [ObservableProperty] private bool _isAnalysing;
    [ObservableProperty] private string _analysisStepText = "";
    [ObservableProperty] private string _analysisSummary = "";
    [ObservableProperty] private bool _analysisIsDemo;
    [ObservableProperty] private bool _hasAnalysisResult;
    [ObservableProperty] private string _analysisErrorText = "";
    [ObservableProperty] private bool _hasAnalysisError;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public VideoPlayerViewModel(IVideoService videos, IVideoStatsCalculator statsCalculator,
        INavigationService nav, IDialogService dialogs, IVideoAnalysisService analyses,
        IAppSettingService appSettings, ISpeechService speech, ISessionService session)
    {
        _analyses = analyses;
        _appSettings = appSettings;
        _speech = speech;
        _session = session;
        _videos = videos;
        _statsCalculator = statsCalculator;
        _nav = nav;
        _dialogs = dialogs;
        Title = "Lecteur vidéo";
    }

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is not Guid clipId) return;
        _clipId = clipId;
        await LoadClipAsync();
        await ReloadMarkersAsync();
        await LoadCompareClipsAsync();
        await ReloadAnalysesAsync();
    }

    private async Task LoadClipAsync()
    {
        try
        {
            var clip = await _videos.GetAsync(_clipId);
            if (clip == null)
            {
                ErrorMessage = "Clip introuvable.";
                return;
            }
            ClipTitle = clip.Title;
            _playerId = clip.PlayerId;
            CanRunAnalysis = _session is ICurrentUserContext ctx && ctx.Can(Permission.RunVideoAnalysis);
            CanPromote = _session is ICurrentUserContext promoteCtx && promoteCtx.Can(Permission.PublishSocial);
            Title = clip.Title;
            PlayerName = clip.PlayerName;
            IsBestMoment = clip.IsBestMoment;
            VisibleToPlayer = clip.VisibleToPlayer;
            CanManageVisibility = _session is ICurrentUserContext visibilityCtx
                                  && visibilityCtx.Can(Permission.UploadVideos);
            DurationSec = clip.DurationSec;
            DurationText = Mappers.FormatDuration(DurationSec);
            MediaSource = ToUri(clip.FilePath);
            ShowConvert = !clip.FilePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    private async Task LoadCompareClipsAsync()
    {
        try
        {
            var clip = await _videos.GetAsync(_clipId);
            if (clip == null) return;
            CompareClips.Clear();
            foreach (var item in await _videos.ListForPlayerAsync(clip.PlayerId))
            {
                if (item.Id != _clipId) CompareClips.Add(item);
            }
        }
        catch { /* comparaison facultative */ }
    }

    private async Task ReloadMarkersAsync()
    {
        try
        {
            var markers = await _videos.GetMarkersAsync(_clipId);
            Markers.Clear();
            foreach (var marker in markers)
                Markers.Add(new VideoMarkerRow(marker.Id, marker.TimeSec, marker.Type, marker.Note));
            HasMarkers = Markers.Count > 0;
            RefreshStats(markers);
            MarkersChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    private void RefreshStats(IReadOnlyList<VideoMarkerInfo> markers)
    {
        var stats = _statsCalculator.Compute(markers);
        TypeCounts.Clear();
        foreach (var type in Enum.GetValues<VideoMarkerType>())
        {
            TypeCounts.Add(new VideoTypeCountRow(
                Mappers.MarkerText(type), stats.CountsByType[type], Mappers.MarkerKind(type)));
        }
        RatioText = stats.NegativeCount == 0
            ? stats.PositiveCount == 0 ? "Aucune action comptabilisée" : $"{stats.PositiveCount} action(s) positive(s), aucune erreur"
            : $"Ratio positif/négatif : {stats.Ratio!.Value.ToString("0.0", Fr)}";
        PositiveShareText = $"Part d'actions positives : {stats.PositiveShare.ToString("P0", Fr)}";
    }

    // ===== Retour de la vue (MediaElement) =====

    public void OnMediaOpened(double durationSec)
    {
        if (durationSec > 0) DurationSec = durationSec;
        DurationText = Mappers.FormatDuration(DurationSec);
        if (DurationSec > 0 && (CutEndText == "00:00"))
            CutEndText = Mappers.FormatDuration(DurationSec);
    }

    // La vue appelle ceci periodiquement avec la position reelle du lecteur
    public void OnPositionTick(double positionSec, double durationSec)
    {
        if (durationSec > 0 && Math.Abs(durationSec - DurationSec) > 0.5)
        {
            DurationSec = durationSec;
            DurationText = Mappers.FormatDuration(durationSec);
        }
        CurrentPositionSec = Math.Max(0, positionSec);
    }

    public void OnMediaEnded()
    {
        IsPlaying = false;
        if (DurationSec > 0) CurrentPositionSec = DurationSec;
        PlayPauseCommand.NotifyCanExecuteChanged();
    }

    public void OnMediaFailed() =>
        ErrorMessage = "Ce format vidéo ne peut pas être lu directement par le lecteur. " +
                       "Convertissez le clip avec FFmpeg (bouton « Convertir en MP4 ») puis relancez la lecture.";

    partial void OnCurrentPositionSecChanged(double value) =>
        CurrentPositionText = Mappers.FormatDuration(value);

    partial void OnSelectedCompareClipChanged(VideoListItem? value)
    {
        IsCompareVisible = value != null;
        CompareSource = value == null ? null : ToUri(value.FilePath);
    }

    partial void OnSelectedMarkerChanged(VideoMarkerRow? value) =>
        MarkerNoteEdit = value?.Note ?? "";

    // ===== Commandes de lecture =====

    [RelayCommand]
    private void PlayPause()
    {
        IsPlaying = !IsPlaying;
        PlaybackRequested?.Invoke(this, IsPlaying);
    }

    [RelayCommand]
    private void StepBack() => SeekTo(CurrentPositionSec - 0.04);

    [RelayCommand]
    private void StepForward() => SeekTo(CurrentPositionSec + 0.04);

    [RelayCommand]
    private void SeekToMarker(VideoMarkerRow? row)
    {
        if (row == null) return;
        SelectedMarker = row;
        SeekTo(row.TimeSec);
    }

    public void SeekTo(double seconds)
    {
        var target = Math.Clamp(seconds, 0, DurationSec > 0 ? DurationSec : seconds);
        CurrentPositionSec = target;
        SeekRequested?.Invoke(this, target);
    }

    [RelayCommand]
    private void Back() => _nav.NavigateTo<VideosViewModel>();

    // ===== Marqueurs =====

    [RelayCommand]
    private async Task AddMarkerAsync(VideoMarkerType type)
    {
        try
        {
            ErrorMessage = "";
            await _videos.AddMarkerAsync(_clipId, CurrentPositionSec, type,
                string.IsNullOrWhiteSpace(MarkerNoteText) ? null : MarkerNoteText.Trim());
            MarkerNoteText = "";
            await ReloadMarkersAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task DeleteMarkerAsync(VideoMarkerRow? row)
    {
        var target = row ?? SelectedMarker;
        if (target == null) return;
        try
        {
            ErrorMessage = "";
            await _videos.DeleteMarkerAsync(target.Id);
            if (SelectedMarker?.Id == target.Id) SelectedMarker = null;
            await ReloadMarkersAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task SaveMarkerNoteAsync()
    {
        if (SelectedMarker == null) return;
        try
        {
            ErrorMessage = "";
            await _videos.UpdateMarkerAsync(SelectedMarker.Id, SelectedMarker.Type, MarkerNoteEdit);
            await ReloadMarkersAsync();
            StatusMessage = "Note du marqueur enregistrée.";
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task PromoteClipAsync() =>
        await _dialogs.ShowDialogAsync<PromotionDialogViewModel>(
            new PromotionDialogParameter(_playerId, _clipId));

    [RelayCommand]
    private async Task ToggleBestMomentAsync()
    {
        try
        {
            ErrorMessage = "";
            await _videos.SetBestMomentAsync(_clipId, !IsBestMoment);
            IsBestMoment = !IsBestMoment;
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task ToggleVisibleToPlayerAsync()
    {
        try
        {
            ErrorMessage = "";
            await _videos.SetVisibleToPlayerAsync(_clipId, !VisibleToPlayer);
            VisibleToPlayer = !VisibleToPlayer;
            StatusMessage = VisibleToPlayer
                ? "Vidéo visible dans l'espace du joueur."
                : "Vidéo masquée dans l'espace du joueur.";
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    // ===== Decoupe et conversion =====

    [RelayCommand]
    private void CutStartHere() => CutStartText = Mappers.FormatDuration(CurrentPositionSec);

    [RelayCommand]
    private void CutEndHere() => CutEndText = Mappers.FormatDuration(CurrentPositionSec);

    [RelayCommand(CanExecute = nameof(CanRunOperation))]
    private async Task CreateCutAsync()
    {
        ErrorMessage = "";
        StatusMessage = "";
        if (!TryParseTime(CutStartText, out var start) || !TryParseTime(CutEndText, out var end))
        {
            ErrorMessage = "Bornes de découpe illisibles : utilisez le format minutes:secondes (ex. 01:30).";
            return;
        }
        if (end <= start)
        {
            ErrorMessage = "La fin de découpe doit être après le début.";
            return;
        }

        await RunOperationAsync(async (progress, ct) =>
        {
            await _videos.CutAsync(_clipId, start, end, null, progress, ct);
        }, "Extrait créé.");
        if (string.IsNullOrEmpty(ErrorMessage))
            _nav.NavigateTo<VideosViewModel>();
    }

    [RelayCommand(CanExecute = nameof(CanRunOperation))]
    private async Task ConvertAsync()
    {
        ErrorMessage = "";
        StatusMessage = "";
        var converted = await RunOperationAsync(async (progress, ct) =>
        {
            await _videos.ConvertToMp4Async(_clipId, progress, ct);
        }, "Clip converti en MP4.");
        if (!converted) return;

        ShowConvert = false;
        await LoadClipAsync();
        StatusMessage = "Clip converti en MP4.";
    }

    [RelayCommand]
    private void CancelOperation() => _operationCts?.Cancel();

    private bool CanRunOperation() => !IsOperationRunning;

    private async Task<bool> RunOperationAsync(Func<IProgress<double>, CancellationToken, Task> operation, string successMessage)
    {
        _operationCts?.Cancel();
        _operationCts = new CancellationTokenSource();
        IsOperationRunning = true;
        OperationProgress = 0;
        CreateCutCommand.NotifyCanExecuteChanged();
        ConvertCommand.NotifyCanExecuteChanged();
        try
        {
            var progress = new Progress<double>(value => OperationProgress = value);
            await operation(progress, _operationCts.Token);
            StatusMessage = successMessage;
            return true;
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Opération annulée.";
            return false;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return false;
        }
        finally
        {
            IsOperationRunning = false;
            CreateCutCommand.NotifyCanExecuteChanged();
            ConvertCommand.NotifyCanExecuteChanged();
        }
    }

    // ===== Analyse IA =====

    private Guid CurrentUserId => _session.CurrentUser?.Id ?? Guid.Empty;

    private async Task ReloadAnalysesAsync(Guid? selectId = null)
    {
        try
        {
            var rows = await _analyses.ListForClipAsync(_clipId);
            Analyses.Clear();
            foreach (var info in rows) Analyses.Add(new VideoAnalysisRow(info));
            SelectedAnalysis = Analyses.FirstOrDefault(a => a.Info.Id == selectId)
                               ?? Analyses.FirstOrDefault(a => a.Info.Status == VideoAnalysisStatus.Done)
                               ?? Analyses.FirstOrDefault();
        }
        catch { Analyses.Clear(); SelectedAnalysis = null; }
    }

    partial void OnSelectedAnalysisChanged(VideoAnalysisRow? value)
    {
        AnalysisSkills.Clear();
        AnalysisStrengths.Clear();
        AnalysisImprovements.Clear();
        AnalysisCaveats.Clear();
        AnalysisMoments.Clear();

        var info = value?.Info;
        AnalysisIsDemo = info?.IsDemo ?? false;
        AnalysisErrorText = info?.Status == VideoAnalysisStatus.Failed
            ? info.ErrorMessage ?? "L'analyse a échoué."
            : "";
        HasAnalysisError = !string.IsNullOrEmpty(AnalysisErrorText);
        var result = info?.Result;
        HasAnalysisResult = result != null;
        AnalysisSummary = result?.Summary ?? info?.Summary ?? "";
        if (result == null) return;

        AnalysisSkills.Add(new AiSkillRow("Dribble", result.Dribbling));
        AnalysisSkills.Add(new AiSkillRow("Passes", result.Passing));
        AnalysisSkills.Add(new AiSkillRow("Placement", result.Positioning));
        AnalysisSkills.Add(new AiSkillRow("Défense", result.Defending));
        foreach (var text in result.Strengths) AnalysisStrengths.Add(text);
        foreach (var text in result.Improvements) AnalysisImprovements.Add(text);
        foreach (var text in result.Caveats) AnalysisCaveats.Add(text);
        foreach (var moment in result.KeyMoments)
            AnalysisMoments.Add(new AiKeyMomentRow(moment.TimeSec, moment.Description));
    }

    [RelayCommand]
    private async Task AnalyzeAiAsync()
    {
        if (_clipId == Guid.Empty || IsAnalysing) return;
        ErrorMessage = "";
        StatusMessage = "";

        // Premier usage par fournisseur : avis de confidentialite avant tout envoi.
        // En mode demonstration, aucun envoi externe : pas de dialogue.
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
                var providerName = AiSettingKeys.ProviderDisplayName(provider);
                if (!await _dialogs.ShowDialogAsync<AiPrivacyDialogViewModel>(providerName)) return;
                await _analyses.AcceptPrivacyAsync(provider);
            }
        }

        _analysisCts?.Cancel();
        _analysisCts = new CancellationTokenSource();
        IsAnalysing = true;
        AnalysisStepText = "Préparation de l'analyse…";
        try
        {
            var progress = new Progress<string>(step => AnalysisStepText = step);
            var info = await _analyses.AnalyzeAsync(_clipId, progress, _analysisCts.Token);
            await ReloadAnalysesAsync(info.Id);
            if (info.Status == VideoAnalysisStatus.Failed)
                ErrorMessage = info.ErrorMessage ?? "L'analyse IA a échoué.";
            else
                StatusMessage = "Analyse terminée. Pensez à la valider avant tout usage.";
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Analyse annulée.";
            await ReloadAnalysesAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsAnalysing = false;
            _analysisCts = null;
        }
    }

    [RelayCommand]
    private void CancelAnalysis() => _analysisCts?.Cancel();

    [RelayCommand]
    private async Task DeleteAnalysisAsync(VideoAnalysisRow? row)
    {
        var target = row ?? SelectedAnalysis;
        if (target == null) return;
        if (!_dialogs.Confirm("Supprimer cette analyse IA ?")) return;
        try
        {
            ErrorMessage = "";
            await _analyses.DeleteAnalysisAsync(target.Info.Id);
            await ReloadAnalysesAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    [RelayCommand]
    private void SeekToMoment(AiKeyMomentRow? moment)
    {
        if (moment != null) SeekTo(moment.TimeSec);
    }

    [RelayCommand]
    private async Task ListenAnalysisAsync()
    {
        var result = SelectedAnalysis?.Info.Result;
        if (result == null)
        {
            ErrorMessage = "Aucune analyse terminée à écouter.";
            return;
        }
        if (!_speech.HasFrenchVoice)
        {
            _dialogs.ShowMessage("Lecture vocale",
                "Aucune voix française installée. Ouvrez Paramètres Windows > Heure et langue > Voix pour en ajouter une.");
            return;
        }

        var text = new StringBuilder();
        text.Append("Analyse indicative générée par IA, à valider par le staff. ");
        if (AnalysisIsDemo) text.Append("Démonstration, contenu fictif. ");
        text.Append(result.Summary).Append(' ');
        void Skill(string title, AiSkillAnalysis skill)
        {
            if (skill.Score.HasValue) text.Append($"{title} : {skill.Score.Value} sur cent. ");
            foreach (var obs in skill.Observations) text.Append(obs).Append(' ');
        }
        Skill("Dribble", result.Dribbling);
        Skill("Passes", result.Passing);
        Skill("Placement", result.Positioning);
        Skill("Défense", result.Defending);
        if (result.Strengths.Count > 0) text.Append("Points forts : ").Append(string.Join(", ", result.Strengths)).Append(". ");
        if (result.Improvements.Count > 0) text.Append("A travailler : ").Append(string.Join(", ", result.Improvements)).Append(". ");

        var spoken = SpokenTextBuilder.Sanitize(text.ToString());
        await _speech.SpeakAsync([new SpeechSegment(nameof(JustificationSection.Summary), spoken)]);
    }

    // Ouvre le dialogue d'evaluation existant pre-rempli : rien n'est enregistre
    // tant que le staff n'a pas clique sur Enregistrer dans le dialogue.
    [RelayCommand]
    private async Task PrepareEvaluationAsync()
    {
        var result = SelectedAnalysis?.Info.Result;
        if (result == null)
        {
            ErrorMessage = "Aucune analyse terminée : lancez d'abord une analyse IA.";
            return;
        }

        var values = new Dictionary<AttributeKey, int>();
        void Add(int? score, AttributeKey key) { if (score.HasValue) values[key] = score.Value; }
        Add(result.Dribbling.Score, AttributeKey.Dribbling);
        Add(result.Passing.Score, AttributeKey.Passing);
        Add(result.Positioning.Score, AttributeKey.Decisions);
        Add(result.Defending.Score, AttributeKey.Tackling);

        var preset = new EvaluationPreset(_playerId, EvaluationContext.Video, values,
            $"Pré-rempli depuis l'analyse IA vidéo « {ClipTitle} » : à valider par le staff avant enregistrement.");
        if (await _dialogs.ShowDialogAsync<EvaluationViewModel>(preset))
            StatusMessage = "Évaluation vidéo enregistrée.";
    }

    private static bool TryParseTime(string? text, out double seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim();
        if (double.TryParse(trimmed, NumberStyles.Any, CultureInfo.InvariantCulture, out var direct) ||
            double.TryParse(trimmed, NumberStyles.Any, Fr, out direct))
        {
            seconds = Math.Max(0, direct);
            return true;
        }
        var parts = trimmed.Split(':');
        if (parts.Length == 2 &&
            int.TryParse(parts[0], out var minutes) &&
            double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var secs))
        {
            seconds = Math.Max(0, minutes * 60 + secs);
            return true;
        }
        return false;
    }

    private static Uri? ToUri(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return new Uri(path); }
        catch { return null; }
    }
}
