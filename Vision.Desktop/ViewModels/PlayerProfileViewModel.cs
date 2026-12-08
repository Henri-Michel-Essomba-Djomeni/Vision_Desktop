using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Benchmark;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Speech;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Ligne generique des onglets : titre, detail, valeur a droite
public record InfoRow(string Title, string Subtitle, string Right);
public record JustificationRow(string Text, JustificationKind Kind);

public partial class PlayerProfileViewModel : ViewModelBase
{
    private static readonly System.Globalization.CultureInfo Fr = Labels.Culture;
    private readonly IPlayerService _players;
    private readonly INavigationService _nav;
    private readonly IDialogService _dialogs;
    private readonly ISettingsService _settings;
    private readonly IReportService _reports;
    private readonly IRadarImageService _radar;
    private readonly IFileDialogService _files;
    private readonly ISessionService _session;
    private readonly ISpeechService _speech;
    private readonly IAppSettingService _appSettings;
    private readonly IVideoService _videos;
    private readonly IBenchmarkService _benchmarks;
    private Guid _playerId;
    private ScoreResult? _score;
    private bool _loadingSpeech;

    public PlayerProfileViewModel(IPlayerService players, INavigationService nav, IDialogService dialogs,
        ISettingsService settings, IReportService reports, IRadarImageService radar, IFileDialogService files,
        ISessionService session, ISpeechService speech, IAppSettingService appSettings, IVideoService videos,
        IBenchmarkService benchmarks)
    {
        _settings = settings;
        _players = players;
        _nav = nav;
        _dialogs = dialogs;
        _reports = reports;
        _radar = radar;
        _files = files;
        _session = session;
        _speech = speech;
        _appSettings = appSettings;
        _videos = videos;
        _benchmarks = benchmarks;
        _speech.SegmentStarted += OnSpeechSegmentStarted;
        _speech.StateChanged += OnSpeechStateChanged;
    }

    [ObservableProperty] private string _fullName = "";
    [ObservableProperty] private string _initials = "";
    [ObservableProperty] private string _clubName = "";
    [ObservableProperty] private string _positionText = "";
    [ObservableProperty] private string _ageText = "";
    [ObservableProperty] private string _heightText = "";
    [ObservableProperty] private string _weightText = "";
    [ObservableProperty] private string _footText = "";
    [ObservableProperty] private string _nationality = "";
    [ObservableProperty] private string _contractText = "";
    [ObservableProperty] private string _statusText = "";

    [ObservableProperty] private double _currentAbility;
    [ObservableProperty] private double _potential;
    [ObservableProperty] private double _performance;
    [ObservableProperty] private double _talentScore;
    [ObservableProperty] private bool _hasPerformance;

    [ObservableProperty] private string _profileText = "";
    [ObservableProperty] private BadgeKind _profileKind;
    [ObservableProperty] private string _archetype = "";
    [ObservableProperty] private string _recommendationText = "";
    [ObservableProperty] private BadgeKind _recommendationKind;
    [ObservableProperty] private double _confidence;
    [ObservableProperty] private string _confidenceText = "";
    [ObservableProperty] private bool _lowConfidence;
    [ObservableProperty] private double _injuryRisk;
    [ObservableProperty] private string _injuryRiskText = "";
    [ObservableProperty] private BadgeKind _injuryRiskKind;

    [ObservableProperty] private IReadOnlyList<string> _radarAxes = Array.Empty<string>();
    [ObservableProperty] private IReadOnlyList<RadarSeries> _radarSeries = Array.Empty<RadarSeries>();
    [ObservableProperty] private string _selectedTab = "stats";

    // Justification structuree affichee par JustificationPanel
    [ObservableProperty] private IReadOnlyList<JustificationItem> _justificationItems = Array.Empty<JustificationItem>();
    [ObservableProperty] private IReadOnlyList<TrendPoint> _trendPoints = Array.Empty<TrendPoint>();

    // Lecture vocale de la justification (activee ou non par utilisateur)
    [ObservableProperty] private bool _speechEnabled = true;
    [ObservableProperty] private bool _isSpeechSpeaking;
    [ObservableProperty] private bool _isSpeechPaused;
    [ObservableProperty] private double _speechRate = 1.0;
    [ObservableProperty] private IReadOnlyList<SpeechVoice> _frenchVoices = Array.Empty<SpeechVoice>();
    [ObservableProperty] private SpeechVoice? _selectedVoice;
    [ObservableProperty] private string _highlightedSectionKey = "";
    public ObservableCollection<InfoRow> MatchRows { get; } = new();
    public ObservableCollection<VideoCardRow> Videos { get; } = new();

    [ObservableProperty] private bool _canViewVideos;
    [ObservableProperty] private bool _hasVideos;
    [ObservableProperty] private bool _canPromote;
    public ObservableCollection<InfoRow> EvaluationRows { get; } = new();
    public ObservableCollection<InfoRow> CareerRows { get; } = new();
    public ObservableCollection<InfoRow> ContractRows { get; } = new();
    public ObservableCollection<InfoRow> GoalRows { get; } = new();
    public ObservableCollection<InfoRow> InjuryRows { get; } = new();
    public ObservableCollection<InfoRow> NoteRows { get; } = new();

    // Onglet Benchmark (version staff nominative, reservee aux roles autorises)
    [ObservableProperty] private bool _hasBenchmarkStaff;
    [ObservableProperty] private bool _benchmarkIsSufficient;
    [ObservableProperty] private string _benchmarkHeaderText = "";
    [ObservableProperty] private string _benchmarkWidenedText = "";
    [ObservableProperty] private string _benchmarkInsufficientText = "";
    [ObservableProperty] private IReadOnlyList<string> _benchmarkSentences = Array.Empty<string>();
    public ObservableCollection<BenchmarkIndicatorRow> BenchmarkRows { get; } = new();
    public ObservableCollection<BenchmarkCohortMember> CohortRows { get; } = new();

    public override Task InitializeAsync(object? parameter)
    {
        if (parameter is Guid id) _playerId = id;
        return LoadAsync();
    }

    [RelayCommand] private void SelectTab(string tab) => SelectedTab = tab;
    [RelayCommand] private void Back() => _nav.NavigateTo<PlayersViewModel>();

    [RelayCommand]
    private async Task LoadAsync()
    {
        var data = await _players.GetProfileAsync(_playerId);
        if (data == null) { _nav.NavigateTo<PlayersViewModel>(); return; }
        var p = data.Player;
        var s = data.Score;
        _score = s;
        await LoadSpeechSettingAsync();
        await LoadVideosAsync();
        var today = DateTime.Today;
        Title = p.FullName;

        FullName = p.FullName;
        Initials = Mappers.Initials(p.FullName);
        ClubName = data.ClubName;
        PositionText = Labels.Position(p.PrimaryPosition);
        AgeText = $"{p.Age(today)} ans";
        HeightText = $"{p.HeightCm} cm";
        WeightText = $"{p.WeightKg} kg";
        FootText = PlayersViewModel.FootText(p.PreferredFoot);
        Nationality = p.Nationality;
        StatusText = PlayersViewModel.StatusText(p.Status);
        ContractText = data.ContractEnd == null ? "Aucun contrat" : data.ContractEnd.Value.ToString("dd/MM/yyyy", Fr);

        CurrentAbility = s.CurrentAbility;
        Potential = s.Potential;
        HasPerformance = s.Performance != null;
        Performance = s.Performance ?? 0;
        TalentScore = s.TalentScore;

        ProfileText = Mappers.ProfileText(s.Profile);
        ProfileKind = Mappers.ProfileKind(s.Profile);
        Archetype = s.Archetype;
        RecommendationText = Labels.Recommendation(s.Recommendation);
        RecommendationKind = Mappers.RecommendationKind(s.Recommendation);
        Confidence = s.Confidence * 100;
        ConfidenceText = Mappers.ConfidenceText(s.Confidence);
        LowConfidence = s.Confidence < 0.5;
        InjuryRisk = s.InjuryRisk;
        InjuryRiskText = Mappers.RiskShortText(s.RiskLevel);
        InjuryRiskKind = Mappers.RiskKind(s.RiskLevel);

        RadarAxes = RadarProfile.Axes(p.PrimaryPosition);
        RadarSeries = new List<RadarSeries>
        {
            new() { Name = p.FullName, ColorHex = "#38BDF8", Values = RadarProfile.Values(data.Attributes, p.PrimaryPosition) }
        };

        JustificationItems = s.Justification;

        FillTabs(p, await _settings.GetConfigAsync());
        await LoadBenchmarkStaffAsync(p);
    }

    // Benchmark staff : agregats + cohorte nominative dans la portee du role.
    // Les roles sans acces a la version nominative gardent l'onglet masque.
    private async Task LoadBenchmarkStaffAsync(Player p)
    {
        HasBenchmarkStaff = false;
        BenchmarkIsSufficient = false;
        BenchmarkRows.Clear();
        CohortRows.Clear();
        try
        {
            var view = await _benchmarks.GetStaffAsync(_playerId);
            var result = view.Benchmark;
            HasBenchmarkStaff = true;
            BenchmarkIsSufficient = result.IsSufficient;
            var (ageMin, ageMax) = BenchmarkTextBuilder.AgeRange(result, p.Age(DateTime.Today));
            BenchmarkSentences = BenchmarkTextBuilder.Build(result,
                BenchmarkTextBuilder.PositionPluralLabel(p.PrimaryPosition), ageMin, ageMax);
            BenchmarkHeaderText = result.IsSufficient
                ? $"Échantillon de {result.SampleSize} joueurs · {string.Join(", ", result.CriteriaUsed)}"
                : "";
            BenchmarkWidenedText = result.WidenedSteps.Count > 0
                ? $"Échantillon élargi : {string.Join(", ", result.WidenedSteps)}"
                : "";
            BenchmarkInsufficientText = result.IsSufficient ? "" : BenchmarkSentences.FirstOrDefault() ?? "";
            foreach (var row in BenchmarkIndicatorRow.From(result)) BenchmarkRows.Add(row);
            foreach (var member in view.Cohort) CohortRows.Add(member);
        }
        catch { HasBenchmarkStaff = false; }
    }

    [RelayCommand]
    private async Task ListenBenchmarkStaffAsync()
    {
        if (BenchmarkSentences.Count == 0) return;
        if (!_speech.HasFrenchVoice)
        {
            _dialogs.ShowMessage("Lecture vocale",
                "Aucune voix française installée. Ouvrez Paramètres Windows > Heure et langue > Voix pour en ajouter une.");
            return;
        }

        _speech.SelectedVoice = SelectedVoice;
        _speech.Rate = SpeechRate;
        await _speech.SpeakAsync(BenchmarkSentences
            .Select((s, i) => new SpeechSegment($"benchmark-staff-{i}", s)).ToList());
    }

    private void FillTabs(Player p, ScoringConfig cfg)
    {
        Fill(MatchRows, p.MatchStats.OrderByDescending(m => m.Date).Select(m => new InfoRow(
            $"vs {m.Opponent} · {m.Competition}",
            $"{m.Date:dd/MM/yyyy} · {m.MinutesPlayed} min · {m.Goals} but(s) · {m.Assists} passe(s) déc.",
            m.Rating.ToString("0.0", Fr))), "Aucun match enregistré.");

        var position = p.PrimaryPosition;
        var evals = p.Evaluations.OrderByDescending(e => e.Date).ToList();
        var rows = new List<InfoRow>();
        for (int i = 0; i < evals.Count; i++)
        {
            double? ca = CurrentAbilityCalculator.EvaluationScore(evals[i].Scores.ToDictionary(x => x.Attribute, x => x.Value), position, cfg);
            double? prev = i + 1 < evals.Count
                ? CurrentAbilityCalculator.EvaluationScore(evals[i + 1].Scores.ToDictionary(x => x.Attribute, x => x.Value), position, cfg)
                : null;
            string delta = ca != null && prev != null ? $" ({(ca - prev >= 0 ? "+" : "")}{Math.Round(ca.Value - prev.Value, 1).ToString("0.0", Fr)})" : "";
            rows.Add(new InfoRow($"{evals[i].Date:dd/MM/yyyy} · {ContextText(evals[i].Context)}",
                string.IsNullOrWhiteSpace(evals[i].Comment) ? $"{evals[i].Scores.Count} attributs notés" : evals[i].Comment!,
                ca == null ? "–" : $"{Math.Round(ca.Value)}{delta}"));
        }
        Fill(EvaluationRows, rows, "Aucune évaluation enregistrée.");

        // Mini-courbe de tendance pour la section Age et potentiel du panneau
        var snapshots = evals.OrderBy(e => e.Date).Select(e => new EvaluationSnapshot
        {
            Date = e.Date, Values = e.Scores.ToDictionary(x => x.Attribute, x => x.Value)
        });
        TrendPoints = CurrentAbilityCalculator.Series(snapshots, position, cfg)
            .Select(pt => new TrendPoint(pt.Date.ToString("MM/yy", Fr), pt.Score)).ToList();

        Fill(CareerRows, p.CareerEntries.OrderByDescending(c => c.StartDate).Select(c => new InfoRow(
            c.Club?.Name ?? "Club",
            $"{c.StartDate:MM/yyyy} – {(c.EndDate == null ? "aujourd'hui" : c.EndDate.Value.ToString("MM/yyyy"))} · {c.Appearances} apparitions · {c.Goals} buts",
            EntryTypeText(c.Type))), "Aucun historique de club.");

        Fill(ContractRows, p.Contracts.OrderByDescending(c => c.EndDate).Select(c => new InfoRow(
            c.Club?.Name ?? "Club",
            $"{c.StartDate:dd/MM/yyyy} – {c.EndDate:dd/MM/yyyy}",
            c.EndDate < DateTime.Today ? "Expiré" : c.EndDate <= DateTime.Today.AddDays(180) ? "Expire bientôt" : "En cours")),
            "Aucun contrat.");

        Fill(GoalRows, p.Goals.OrderBy(g => g.Status).ThenBy(g => g.TargetDate).Select(g => new InfoRow(
            g.Title, $"{GoalCategoryText(g.Category)} · échéance {g.TargetDate:dd/MM/yyyy}",
            g.Status == GoalStatus.Achieved ? "Atteint" : g.Status == GoalStatus.Abandoned ? "Abandonné" : $"{g.Progress} %")),
            "Aucun objectif.");

        Fill(InjuryRows, p.Injuries.OrderByDescending(i => i.StartDate).Select(i => new InfoRow(
            $"{i.Type} · {i.BodyPart}",
            $"{i.StartDate:dd/MM/yyyy} · {SeverityText(i.Severity)}" + (i.ActualReturn == null ? $" · retour prévu {i.ExpectedReturn:dd/MM/yyyy}" : $" · rétabli le {i.ActualReturn:dd/MM/yyyy}"),
            i.ActualReturn == null ? "Active" : "Rétabli")), "Aucune blessure.");

        Fill(NoteRows, p.Notes.OrderByDescending(n => n.CreatedAt).Select(n => new InfoRow(
            n.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy", Fr), n.Content, n.VideoTimestampSec == null ? "" : $"vidéo {n.VideoTimestampSec}s")),
            "Aucune note.");
    }

    private static void Fill(ObservableCollection<InfoRow> target, IEnumerable<InfoRow> rows, string empty)
    {
        target.Clear();
        foreach (var r in rows) target.Add(r);
        if (target.Count == 0) target.Add(new InfoRow(empty, "", ""));
    }

    private static string ContextText(EvaluationContext c) => c switch
        { EvaluationContext.Match => "Match", EvaluationContext.Training => "Entraînement", _ => "Vidéo" };
    private static string EntryTypeText(CareerEntryType t) => t switch
        { CareerEntryType.Youth => "Formation", CareerEntryType.Permanent => "Définitif", CareerEntryType.Loan => "Prêt", _ => "Transfert libre" };
    private static string GoalCategoryText(GoalCategory c) => c switch
        { GoalCategory.Sporting => "Sportif", GoalCategory.Physical => "Physique", GoalCategory.Education => "Formation", _ => "Contrat" };
    private static string SeverityText(InjurySeverity s) => s switch
        { InjurySeverity.Minor => "légère", InjurySeverity.Moderate => "modérée", _ => "grave" };

    [RelayCommand]
    private async Task EditAsync()
    {
        if (await _dialogs.ShowDialogAsync<PlayerEditViewModel>(_playerId)) await LoadAsync();
    }

    [RelayCommand]
    private async Task ArchiveAsync()
    {
        if (!_dialogs.Confirm("Archiver ce joueur ?")) return;
        await _players.ArchiveAsync(_playerId);
        _nav.NavigateTo<PlayersViewModel>();
    }

    [RelayCommand]
    private async Task NewEvaluationAsync()
    {
        if (await _dialogs.ShowDialogAsync<EvaluationViewModel>(_playerId)) await LoadAsync();
    }

    [RelayCommand]
    private async Task AddMatchAsync()
    {
        if (await _dialogs.ShowDialogAsync<MatchEntryViewModel>(_playerId)) await LoadAsync();
    }

    [RelayCommand]
    private async Task AddToShortlistAsync()
    {
        if (await _dialogs.ShowDialogAsync<PlayerShortlistDialogViewModel>(
                new PlayerShortlistParameter(_playerId, FullName)))
            _dialogs.ShowMessage("Shortlist", $"{FullName} a été ajouté à une shortlist.");
    }

    [RelayCommand]
    private async Task ShowScoreBreakdownAsync()
    {
        try
        {
            var input = await _players.BuildScoringInputAsync(_playerId, DateTime.Today);
            var config = await _settings.GetConfigAsync();
            var breakdown = ScoringEngine.Explain(input, config);
            await _dialogs.ShowDialogAsync<ScoreBreakdownDialogViewModel>(
                new ScoreBreakdownParameter(FullName, breakdown));
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Détail du calcul", ex.Message);
        }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        var path = _files.PickSaveFile(Mappers.Initials(FullName) + "-" + FullName.Replace(' ', '_') + ".pdf",
            "Fichiers PDF (*.pdf)|*.pdf");
        if (path == null) return;
        try
        {
            var png = RadarAxes.Count > 0 && RadarSeries.Count > 0
                ? _radar.RenderPng(RadarAxes, RadarSeries)
                : null;
            await _reports.ExportPlayerPdfAsync(_playerId, path, png,
                _session.CurrentUser?.DisplayName ?? "Système");
            _dialogs.ShowExportResult("Export PDF", path);
        }
        catch (Exception ex) { _dialogs.ShowMessage("Export PDF", "Export impossible : " + ex.Message); }
    }

    // ===== Videos du joueur =====

    private async Task LoadVideosAsync()
    {
        CanPromote = _session is ICurrentUserContext promoteCtx && promoteCtx.Can(Permission.PublishSocial);
        CanViewVideos = _session is ICurrentUserContext ctx
                        && ctx.Can(Permission.UploadVideos)
                        && ctx.Role != UserRole.Doctor && ctx.Role != UserRole.Player;
        Videos.Clear();
        if (!CanViewVideos) return;
        try
        {
            foreach (var item in await _videos.ListForPlayerAsync(_playerId))
                Videos.Add(new VideoCardRow(item));
        }
        catch { Videos.Clear(); } // onglet masque si acces refuse
        HasVideos = Videos.Count > 0;
    }

    [RelayCommand]
    private void OpenVideo(VideoCardRow? row)
    {
        if (row != null) _nav.NavigateTo<VideoPlayerViewModel>(row.Item.Id);
    }

    [RelayCommand]
    private async Task ImportVideoAsync()
    {
        if (await _dialogs.ShowDialogAsync<VideoImportDialogViewModel>(_playerId))
            await LoadVideosAsync();
    }

    [RelayCommand]
    private async Task PromotePlayerAsync() =>
        await _dialogs.ShowDialogAsync<PromotionDialogViewModel>(
            new PromotionDialogParameter(_playerId, null));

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
}
