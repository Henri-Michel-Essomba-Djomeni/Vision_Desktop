using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Speech;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

public record ReportPreviewRow(string Label, string Value);

public partial class ReportsViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly IReportService _reports;
    private readonly IRadarImageService _radar;
    private readonly IFileDialogService _files;
    private readonly IDialogService _dialogs;
    private readonly ISessionService _session;
    private readonly ISettingsService _settings;
    private readonly ISpeechService _speech;
    private readonly IAppSettingService _appSettings;
    private ScoreResult? _score;
    private bool _loadingSpeech;
    private IReadOnlyList<PlayerListItem> _allPlayers = Array.Empty<PlayerListItem>();

    public ReportsViewModel(IPlayerService players, IReportService reports, IRadarImageService radar,
        IFileDialogService files, IDialogService dialogs, ISessionService session, ISettingsService settings,
        ISpeechService speech, IAppSettingService appSettings)
    {
        _players = players;
        _reports = reports;
        _radar = radar;
        _files = files;
        _dialogs = dialogs;
        _session = session;
        _settings = settings;
        _speech = speech;
        _appSettings = appSettings;
        _speech.SegmentStarted += OnSpeechSegmentStarted;
        _speech.StateChanged += OnSpeechStateChanged;
        Title = "Rapports";
    }

    [ObservableProperty] private Option<Guid>? _selectedPlayerOption;
    [ObservableProperty] private IReadOnlyList<string> _radarAxes = Array.Empty<string>();
    [ObservableProperty] private IReadOnlyList<RadarSeries> _radarSeries = Array.Empty<RadarSeries>();
    [ObservableProperty] private string _errorText = "";

    // Donnees du JustificationPanel (aperçu en pleine largeur)
    [ObservableProperty] private IReadOnlyList<JustificationItem> _justificationItems = Array.Empty<JustificationItem>();
    [ObservableProperty] private IReadOnlyList<TrendPoint> _trendPoints = Array.Empty<TrendPoint>();
    [ObservableProperty] private double _talentScore;
    [ObservableProperty] private double _currentAbility;
    [ObservableProperty] private double _potentialScore;
    [ObservableProperty] private double _performanceValue;
    [ObservableProperty] private bool _hasPerformance;
    [ObservableProperty] private string _recommendationText = "";
    [ObservableProperty] private BadgeKind _recommendationKind;

    // Lecture vocale de la justification (activee ou non par utilisateur)
    [ObservableProperty] private bool _speechEnabled = true;
    [ObservableProperty] private bool _isSpeechSpeaking;
    [ObservableProperty] private bool _isSpeechPaused;
    [ObservableProperty] private double _speechRate = 1.0;
    [ObservableProperty] private IReadOnlyList<SpeechVoice> _frenchVoices = Array.Empty<SpeechVoice>();
    [ObservableProperty] private SpeechVoice? _selectedVoice;
    [ObservableProperty] private string _highlightedSectionKey = "";

    public ObservableCollection<Option<Guid>> Players { get; } = new();
    public ObservableCollection<ReportPreviewRow> Preview { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        _allPlayers = await _players.GetListAsync(new PlayerFilter());
        Players.Clear();
        foreach (var p in _allPlayers) Players.Add(new Option<Guid>(p.FullName, p.Id));
        SelectedPlayerOption = parameter is Guid id
            ? Players.FirstOrDefault(o => o.Value == id) ?? Players.FirstOrDefault()
            : Players.FirstOrDefault();
        await LoadPreviewAsync();
    }

    partial void OnSelectedPlayerOptionChanged(Option<Guid>? value)
    {
        if (value != null) _ = LoadPreviewAsync();
    }

    private async Task LoadPreviewAsync()
    {
        var id = SelectedPlayerOption?.Value;
        if (id == null) return;
        // Changement de joueur : la lecture en cours concerne l'ancien rapport
        _speech.Stop();
        HighlightedSectionKey = "";
        try
        {
            var data = await _players.GetProfileAsync(id.Value);
            if (data == null) return;
            var p = data.Player;
            var s = data.Score;
            _score = s;
            await LoadSpeechSettingAsync();
            var minutes = p.MatchStats.Sum(m => m.MinutesPlayed);

            Preview.Clear();
            void Add(string label, string value) => Preview.Add(new ReportPreviewRow(label, value));
            Add("Identité", $"{Labels.Position(p.PrimaryPosition)} · {data.ClubName} · {p.Age(DateTime.Today)} ans");
            Add("Niveau", s.CurrentAbility.ToString("0.0", Labels.Culture));
            Add("Potentiel", s.Potential.ToString("0.0", Labels.Culture));
            Add("Performance", s.Performance?.ToString("0.0", Labels.Culture) ?? "—");
            Add("Talent global", s.TalentScore.ToString("0.0", Labels.Culture));
            Add("Profil", Labels.Profile(s.Profile));
            Add("Recommandation", Labels.Recommendation(s.Recommendation));

            // Justification structuree : affichee par le panneau, plus en paragraphes
            TalentScore = s.TalentScore;
            CurrentAbility = s.CurrentAbility;
            PotentialScore = s.Potential;
            HasPerformance = s.Performance != null;
            PerformanceValue = s.Performance ?? 0;
            RecommendationText = Labels.Recommendation(s.Recommendation);
            RecommendationKind = Mappers.RecommendationKind(s.Recommendation);
            JustificationItems = s.Justification;

            var cfg = await _settings.GetConfigAsync();
            var snapshots = p.Evaluations.OrderBy(e => e.Date).Select(e => new EvaluationSnapshot
            {
                Date = e.Date, Values = e.Scores.ToDictionary(x => x.Attribute, x => x.Value)
            });
            TrendPoints = CurrentAbilityCalculator.Series(snapshots, p.PrimaryPosition, cfg)
                .Select(pt => new TrendPoint(pt.Date.ToString("MM/yy", Labels.Culture), pt.Score)).ToList();

            Add("Statistiques", $"{p.MatchStats.Count} match(s) · {p.MatchStats.Sum(m => m.Goals)} but(s) · " +
                                $"{p.MatchStats.Sum(m => m.Assists)} passe(s) déc. · {minutes} min");

            RadarAxes = RadarProfile.Axes(p.PrimaryPosition);
            RadarSeries = new List<RadarSeries>
            {
                new() { Name = p.FullName, ColorHex = "#38BDF8", Values = RadarProfile.Values(data.Attributes, p.PrimaryPosition) }
            };
            ErrorText = "";
        }
        catch (Exception ex) { ErrorText = "Aperçu impossible : " + ex.Message; }
    }

    [RelayCommand]
    private async Task ShowScoreBreakdownAsync()
    {
        if (SelectedPlayerOption == null) return;
        try
        {
            var input = await _players.BuildScoringInputAsync(SelectedPlayerOption.Value, DateTime.Today);
            var config = await _settings.GetConfigAsync();
            var breakdown = ScoringEngine.Explain(input, config);
            await _dialogs.ShowDialogAsync<ScoreBreakdownDialogViewModel>(
                new ScoreBreakdownParameter(SelectedPlayerOption.Label, breakdown));
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Détail du calcul", ex.Message);
        }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (SelectedPlayerOption == null) return;
        var path = _files.PickSaveFile(SafeFileName(SelectedPlayerOption.Label) + ".pdf", "Fichiers PDF (*.pdf)|*.pdf");
        if (path == null) return;

        IsBusy = true;
        try
        {
            byte[]? png = null;
            if (RadarAxes.Count > 0 && RadarSeries.Count > 0) png = _radar.RenderPng(RadarAxes, RadarSeries);
            var author = _session.CurrentUser?.DisplayName ?? "Système";
            await _reports.ExportPlayerPdfAsync(SelectedPlayerOption.Value, path, png, author);
            _dialogs.ShowExportResult("Export PDF", path);
        }
        catch (Exception ex)
        {
            ErrorText = "Export PDF impossible : " + ex.Message;
            _dialogs.ShowMessage("Export PDF", ErrorText);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        var path = _files.PickSaveFile("vision-joueurs.csv", "Fichiers CSV (*.csv)|*.csv");
        if (path == null) return;

        IsBusy = true;
        try
        {
            await _reports.ExportPlayersCsvAsync(_allPlayers, path);
            _dialogs.ShowExportResult("Export CSV", path);
        }
        catch (Exception ex)
        {
            ErrorText = "Export CSV impossible : " + ex.Message;
            _dialogs.ShowMessage("Export CSV", ErrorText);
        }
        finally { IsBusy = false; }
    }

    // ===== Lecture vocale =====

    private Guid CurrentUserId => _session.CurrentUser?.Id ?? Guid.Empty;

    private async Task LoadSpeechSettingAsync()
    {
        try
        {
            FrenchVoices = _speech.FrenchVoices;
            SelectedVoice ??= FrenchVoices.FirstOrDefault();
            var raw = CurrentUserId == Guid.Empty
                ? null
                : await _appSettings.GetAsync(CurrentUserId, SpeechSettingKeys.Enabled);
            _loadingSpeech = true;
            SpeechEnabled = raw == null || raw == "true";
            _loadingSpeech = false;
        }
        catch { SpeechEnabled = true; }
    }

    partial void OnSpeechEnabledChanged(bool value)
    {
        if (!_loadingSpeech && CurrentUserId != Guid.Empty)
            _ = _appSettings.SetAsync(CurrentUserId, SpeechSettingKeys.Enabled, value ? "true" : "false");
        if (!value) _speech.Stop();
        ListenSpeechCommand.NotifyCanExecuteChanged();
    }

    partial void OnSpeechRateChanged(double value) => _speech.Rate = value;

    partial void OnSelectedVoiceChanged(SpeechVoice? value)
    {
        if (value != null) _speech.SelectedVoice = value;
    }

    private void OnSpeechSegmentStarted(object? sender, string key) =>
        UiInvoke(() => HighlightedSectionKey = key);

    private void OnSpeechStateChanged(object? sender, EventArgs e) => UiInvoke(() =>
    {
        IsSpeechSpeaking = _speech.IsSpeaking;
        IsSpeechPaused = _speech.IsPaused;
        if (!_speech.IsSpeaking) HighlightedSectionKey = "";
        ListenSpeechCommand.NotifyCanExecuteChanged();
        PauseResumeSpeechCommand.NotifyCanExecuteChanged();
        StopSpeechCommand.NotifyCanExecuteChanged();
    });

    private static void UiInvoke(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess()) action();
        else dispatcher.InvokeAsync(action);
    }

    private bool CanListenSpeech() => SpeechEnabled && !IsSpeechSpeaking && _score != null;
    private bool CanPauseResumeSpeech() => IsSpeechSpeaking;
    private bool CanStopSpeech() => IsSpeechSpeaking;

    [RelayCommand(CanExecute = nameof(CanListenSpeech))]
    private async Task ListenSpeechAsync()
    {
        if (_score == null) return;
        if (!SpeechEnabled)
        {
            _dialogs.ShowMessage("Lecture vocale",
                "La lecture vocale est désactivée pour votre compte. Cochez la case « Lecture vocale » pour l'activer.");
            return;
        }
        if (!_speech.HasFrenchVoice)
        {
            _dialogs.ShowMessage("Lecture vocale",
                "Aucune voix française installée. Ouvrez Paramètres Windows > Heure et langue > Voix pour en ajouter une.");
            return;
        }

        _speech.SelectedVoice = SelectedVoice;
        _speech.Rate = SpeechRate;
        await _speech.SpeakAsync(SpokenTextBuilder.Build(_score));
    }

    [RelayCommand(CanExecute = nameof(CanPauseResumeSpeech))]
    private void PauseResumeSpeech()
    {
        if (_speech.IsPaused) _speech.Resume();
        else _speech.Pause();
    }

    [RelayCommand(CanExecute = nameof(CanStopSpeech))]
    private void StopSpeech()
    {
        _speech.Stop();
        HighlightedSectionKey = "";
    }

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
    }
}
