using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Benchmark;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Speech;
using Vision.Application.Tactics;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class MySpaceViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly ICurrentUserContext _user;
    private readonly ISettingsService _settings;
    private readonly ITelegramLinkService _link;
    private readonly IDialogService _dialogs;
    private readonly ISpeechService _speech;
    private readonly IAppSettingService _appSettings;
    private readonly ISnapshotService _snapshots;
    private readonly IActivityService _activity;
    private readonly IBenchmarkService _benchmark;
    private readonly IPollService _polls;
    private readonly IVideoService _videos;
    private readonly ICareerService _career;
    private readonly INotificationService _notifications;
    private readonly IAiClientFactory _aiFactory;
    private readonly INavigationService _nav;
    private readonly ILineupService _lineupsSvc;
    private readonly ITacticsService _tacticsSvc;
    private ScoreResult? _score;
    private BenchmarkResult? _benchmarkResult;
    private int _playerAge;
    private Position _playerPosition;
    private bool _loadingSpeech;
    private static readonly System.Globalization.CultureInfo Fr = Labels.Culture;

    [ObservableProperty] private bool _hasPlayer;
    [ObservableProperty] private string _emptyMessage = "Aucun joueur n'est lié à votre compte.";
    [ObservableProperty] private string _fullName = "";
    [ObservableProperty] private string _initials = "";
    [ObservableProperty] private string _clubName = "";
    [ObservableProperty] private string _positionText = "";
    [ObservableProperty] private string _ageText = "";
    [ObservableProperty] private string _heightWeightText = "";
    [ObservableProperty] private string _contractText = "";

    [ObservableProperty] private double _currentAbility;
    [ObservableProperty] private double _potential;
    [ObservableProperty] private double _performance;
    [ObservableProperty] private double _talentScore;
    [ObservableProperty] private bool _hasPerformance;

    [ObservableProperty] private string _profileText = "";
    [ObservableProperty] private BadgeKind _profileKind;
    [ObservableProperty] private string _archetype = "";
    [ObservableProperty] private double _confidence;
    [ObservableProperty] private string _confidenceText = "";
    [ObservableProperty] private double _injuryRisk;
    [ObservableProperty] private string _injuryRiskText = "";
    [ObservableProperty] private BadgeKind _injuryRiskKind;

    [ObservableProperty] private IReadOnlyList<string> _radarAxes = Array.Empty<string>();
    [ObservableProperty] private IReadOnlyList<RadarSeries> _radarSeries = Array.Empty<RadarSeries>();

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

    // Liaison Telegram du compte connecte
    [ObservableProperty] private bool _telegramConfigured;
    [ObservableProperty] private bool _isTelegramLinked;
    [ObservableProperty] private string _telegramStatusText = "Vérification du canal Telegram...";
    [ObservableProperty] private bool _telegramBusy;

    // Portail a onglets : evolution, profil, comparaisons et listes du joueur
    [ObservableProperty] private string _selectedPeriod = "30";
    [ObservableProperty] private IReadOnlyList<TrendPoint> _evolutionPoints = Array.Empty<TrendPoint>();
    [ObservableProperty] private IReadOnlyList<ActivityDayInfo> _activityDays = Array.Empty<ActivityDayInfo>();
    [ObservableProperty] private string _levelVariationText = "";
    [ObservableProperty] private Brush _levelVariationBrush = Brushes.Gray;
    [ObservableProperty] private string _potentialVariationText = "";
    [ObservableProperty] private Brush _potentialVariationBrush = Brushes.Gray;
    [ObservableProperty] private string _talentVariationText = "";
    [ObservableProperty] private Brush _talentVariationBrush = Brushes.Gray;

    public ObservableCollection<InfoRow> MatchRows { get; } = new();
    public ObservableCollection<InfoRow> EvaluationRows { get; } = new();
    public ObservableCollection<MyGoalRow> GoalRows { get; } = new();
    public ObservableCollection<VideoCardRow> VideoRows { get; } = new();
    public ObservableCollection<PlayerPollRow> PollRows { get; } = new();
    public ObservableCollection<PlayerNotificationRow> NotificationRows { get; } = new();
    public ObservableCollection<BenchmarkIndicatorRow> BenchmarkRows { get; } = new();

    [ObservableProperty] private bool _hasBenchmark;
    [ObservableProperty] private string _benchmarkHeaderText = "";
    [ObservableProperty] private string _benchmarkWidenedText = "";
    [ObservableProperty] private string _benchmarkInsufficientText = "";
    [ObservableProperty] private IReadOnlyList<string> _benchmarkSentences = Array.Empty<string>();
    [ObservableProperty] private bool _aiConfigured;
    [ObservableProperty] private bool _hasVideos;
    [ObservableProperty] private bool _hasPolls;
    [ObservableProperty] private bool _hasNotifications;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasAiText))] private string _aiText = "";
    [ObservableProperty] private bool _aiBusy;

    // Onglet Mon equipe : prochaine composition publiee, seances, strategies
    [ObservableProperty] private bool _hasMyTeam;
    [ObservableProperty] private string _myTeamTitleText = "";
    [ObservableProperty] private IReadOnlyList<PitchSlotView> _myTeamPitchSlots = Array.Empty<PitchSlotView>();
    [ObservableProperty] private Guid? _myPlayerId;
    [ObservableProperty] private string _myPositionText = "";
    [ObservableProperty] private string _myInstructionText = "";
    [ObservableProperty] private string _myBenchText = "";
    [ObservableProperty] private IReadOnlyList<string> _mySessionLines = Array.Empty<string>();
    [ObservableProperty] private IReadOnlyList<string> _myStrategyLines = Array.Empty<string>();

    public bool HasAiText => !string.IsNullOrWhiteSpace(AiText);

    public bool CanLinkTelegram => TelegramConfigured && !IsTelegramLinked;
    public bool CanUnlinkTelegram => IsTelegramLinked;

    public MySpaceViewModel(IPlayerService players, ICurrentUserContext user, ISettingsService settings,
        ITelegramLinkService link, IDialogService dialogs, ISpeechService speech, IAppSettingService appSettings,
        ISnapshotService snapshots, IActivityService activity, IBenchmarkService benchmark, IPollService polls,
        IVideoService videos, ICareerService career, INotificationService notifications,
        IAiClientFactory aiFactory, INavigationService nav, ILineupService lineupsSvc, ITacticsService tacticsSvc)
    {
        _players = players;
        _user = user;
        _settings = settings;
        _link = link;
        _dialogs = dialogs;
        _speech = speech;
        _appSettings = appSettings;
        _snapshots = snapshots;
        _activity = activity;
        _benchmark = benchmark;
        _polls = polls;
        _videos = videos;
        _career = career;
        _notifications = notifications;
        _aiFactory = aiFactory;
        _nav = nav;
        _lineupsSvc = lineupsSvc;
        _tacticsSvc = tacticsSvc;
        _speech.SegmentStarted += OnSpeechSegmentStarted;
        _speech.StateChanged += OnSpeechStateChanged;
        Title = "Mon espace";
    }

    public override Task InitializeAsync(object? parameter) => LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            await LoadTelegramStatusAsync();
            if (_user.PlayerId == null)
            {
                HasPlayer = false;
                EmptyMessage = "Aucun joueur n'est lié à votre compte. Contactez un administrateur.";
                return;
            }

            var data = await _players.GetProfileAsync(_user.PlayerId.Value);
            if (data == null)
            {
                HasPlayer = false;
                EmptyMessage = "Impossible de charger votre profil joueur.";
                return;
            }

            var p = data.Player;
            var s = data.Score;
            var today = DateTime.Today;
            HasPlayer = true;
            FullName = p.FullName;
            Initials = Mappers.Initials(p.FullName);
            ClubName = data.ClubName;
            PositionText = Labels.Position(p.PrimaryPosition);
            AgeText = $"{p.Age(today)} ans";
            HeightWeightText = $"{p.HeightCm} cm · {p.WeightKg} kg";
            ContractText = data.ContractEnd == null ? "Aucun contrat" : $"Contrat jusqu'au {data.ContractEnd.Value.ToString("dd/MM/yyyy", Fr)}";
            _playerAge = p.Age(today);
            _playerPosition = p.PrimaryPosition;

            CurrentAbility = s.CurrentAbility;
            Potential = s.Potential;
            HasPerformance = s.Performance != null;
            Performance = s.Performance ?? 0;
            TalentScore = s.TalentScore;

            ProfileText = Mappers.ProfileText(s.Profile);
            ProfileKind = Mappers.ProfileKind(s.Profile);
            Archetype = s.Archetype;
            Confidence = s.Confidence * 100;
            ConfidenceText = Mappers.ConfidenceText(s.Confidence);
            InjuryRisk = s.InjuryRisk;
            InjuryRiskKind = Mappers.RiskKind(s.RiskLevel);
            InjuryRiskText = Mappers.RiskShortText(s.RiskLevel);

            RadarAxes = data.Attributes.Select(a => Labels.Attribute(a.Key)).ToList();
            RadarSeries =
            [
                new RadarSeries
                {
                    Name = "Moi",
                    Values = data.Attributes.Select(a => a.Value).ToList(),
                    ColorHex = "#2D7FF9"
                }
            ];

            // Version joueur : aucune blessure detaillee dans la justification affichee
            JustificationItems = s.Justification
                .Where(i => !(i.Title?.StartsWith("Risque de blessure", StringComparison.OrdinalIgnoreCase) == true
                            || i.Title?.StartsWith("Blessure active", StringComparison.OrdinalIgnoreCase) == true))
                .ToList();
            _score = s;
            await LoadSpeechSettingAsync();
            var cfg = await _settings.GetConfigAsync();
            var snapshots = p.Evaluations.OrderBy(e => e.Date).Select(e => new EvaluationSnapshot
            {
                Date = e.Date, Values = e.Scores.ToDictionary(x => x.Attribute, x => x.Value)
            });
            TrendPoints = CurrentAbilityCalculator.Series(snapshots, p.PrimaryPosition, cfg)
                .Select(pt => new TrendPoint(pt.Date.ToString("MM/yy", Fr), pt.Score)).ToList();

            FillPlayerRows(p, cfg);
            await LoadEvolutionAsync();
            await LoadBenchmarkAsync();
            await LoadGoalsAsync(p.Id);
            await LoadVideosAsync(p.Id);
            await LoadPlayerPollsAsync();
            await LoadNotificationsAsync();
            await LoadMyTeamAsync();
        }
        catch (Exception ex)
        {
            HasPlayer = false;
            EmptyMessage = ex.Message;
        }
        finally { IsBusy = false; }
    }

    // ===== Onglets du portail =====

    private void FillPlayerRows(Player p, ScoringConfig cfg)
    {
        MatchRows.Clear();
        foreach (var m in p.MatchStats.OrderByDescending(x => x.Date))
            MatchRows.Add(new InfoRow(
                $"vs {m.Opponent} · {m.Competition}",
                $"{m.Date:dd/MM/yyyy} · {m.MinutesPlayed} min · {m.Goals} but(s) · {m.Assists} passe(s) déc.",
                m.Rating.ToString("0.0", Fr)));
        if (MatchRows.Count == 0) MatchRows.Add(new InfoRow("Aucun match enregistré.", "", ""));

        // Evaluations affichees sans commentaires internes : date, contexte, niveau et evolution
        EvaluationRows.Clear();
        var evals = p.Evaluations.OrderByDescending(e => e.Date).ToList();
        for (int i = 0; i < evals.Count; i++)
        {
            double? ca = CurrentAbilityCalculator.EvaluationScore(
                evals[i].Scores.ToDictionary(x => x.Attribute, x => x.Value), p.PrimaryPosition, cfg);
            double? prev = i + 1 < evals.Count
                ? CurrentAbilityCalculator.EvaluationScore(
                    evals[i + 1].Scores.ToDictionary(x => x.Attribute, x => x.Value), p.PrimaryPosition, cfg)
                : null;
            string delta = ca != null && prev != null
                ? $" ({(ca - prev >= 0 ? "+" : "")}{(ca.Value - prev.Value).ToString("0.0", Fr)})" : "";
            EvaluationRows.Add(new InfoRow(
                $"{evals[i].Date:dd/MM/yyyy} · {ContextText(evals[i].Context)}",
                $"{evals[i].Scores.Count} attributs notés",
                ca == null ? "–" : $"{Math.Round(ca.Value)}{delta}"));
        }
        if (EvaluationRows.Count == 0) EvaluationRows.Add(new InfoRow("Aucune évaluation enregistrée.", "", ""));
    }

    private static string ContextText(EvaluationContext c) => c switch
        { EvaluationContext.Match => "Match", EvaluationContext.Training => "Entraînement", _ => "Vidéo" };

    [RelayCommand]
    private async Task SelectPeriodAsync(string? period)
    {
        SelectedPeriod = period is "7" or "season" ? period : "30";
        await LoadEvolutionAsync();
    }

    // Evolution : courbe des instantanes, calendrier d'activite et cartes de variation
    private async Task LoadEvolutionAsync()
    {
        if (_user.PlayerId == null) return;
        var today = DateTime.Today;
        var (from, suffix) = SelectedPeriod switch
        {
            "7" => (today.AddDays(-6), "depuis 7 jours"),
            "season" => (today.AddDays(-364), "cette saison"),
            _ => (today.AddDays(-29), "depuis 30 jours")
        };

        try
        {
            var snaps = await _snapshots.GetRangeAsync(_user.PlayerId.Value, from, today);
            EvolutionPoints = snaps
                .Select(s => new TrendPoint(
                    s.Date.ToString(SelectedPeriod == "season" ? "MM/yy" : "dd/MM", Fr),
                    s.CurrentAbility))
                .ToList();
            ActivityDays = (await _activity.GetRangeAsync(_user.PlayerId.Value, from, today)).Days;

            if (_score != null && snaps.Count > 0)
            {
                var first = snaps[0];
                (LevelVariationText, LevelVariationBrush) =
                    Variation(_score.CurrentAbility - first.CurrentAbility, suffix);
                (PotentialVariationText, PotentialVariationBrush) =
                    Variation(_score.Potential - first.Potential, suffix);
                (TalentVariationText, TalentVariationBrush) =
                    Variation(_score.TalentScore - first.TalentScore, suffix);
            }
        }
        catch { /* les cartes restent neutres si l'historique est indisponible */ }
    }

    private static (string Text, Brush Brush) Variation(double delta, string suffix)
    {
        var value = delta.ToString("+0.0;-0.0;0.0", Fr);
        if (delta >= 0.05) return ($"▲ {value} {suffix}", ResBrush("Brush.Success", Brushes.SeaGreen));
        if (delta <= -0.05) return ($"▼ {value} {suffix}", ResBrush("Brush.Danger", Brushes.IndianRed));
        return ($"— {value} {suffix}", ResBrush("Brush.TextMuted", Brushes.Gray));
    }

    private static Brush ResBrush(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;

    // Comparaisons : benchmark anonyme du joueur connecte uniquement
    private async Task LoadBenchmarkAsync()
    {
        if (_user.PlayerId == null) return;
        try
        {
            _benchmarkResult = await _benchmark.GetAsync(_user.PlayerId.Value);
            var result = _benchmarkResult;
            HasBenchmark = result.IsSufficient;
            var (ageMin, ageMax) = BenchmarkTextBuilder.AgeRange(result, _playerAge);
            BenchmarkSentences = BenchmarkTextBuilder.Build(result,
                BenchmarkTextBuilder.PositionPluralLabel(_playerPosition), ageMin, ageMax);
            BenchmarkHeaderText = result.IsSufficient
                ? $"Échantillon de {result.SampleSize} joueurs · {string.Join(", ", result.CriteriaUsed)}"
                : "";
            BenchmarkWidenedText = result.WidenedSteps.Count > 0
                ? $"Échantillon élargi : {string.Join(", ", result.WidenedSteps)}"
                : "";
            BenchmarkInsufficientText = result.IsSufficient ? "" : BenchmarkSentences.FirstOrDefault() ?? "";
            BenchmarkRows.Clear();
            foreach (var row in BenchmarkIndicatorRow.From(result)) BenchmarkRows.Add(row);
        }
        catch { _benchmarkResult = null; }

        try { AiConfigured = await _aiFactory.ResolveAsync() != null; }
        catch { AiConfigured = false; }
    }

    // Reformulation IA du seul resultat agrege (aucun nom envoye)
    [RelayCommand]
    private async Task ReformulateAiAsync()
    {
        if (_benchmarkResult is not { IsSufficient: true }) return;
        AiBusy = true;
        AiText = "";
        try
        {
            var selection = await _aiFactory.ResolveAsync();
            if (selection == null)
            {
                _dialogs.ShowMessage("Mes comparaisons",
                    "Aucun fournisseur IA n'est configuré. Le texte déterministe ci-dessus reste affiché.");
                return;
            }

            if (!await _aiFactory.PrivacyAcceptedAsync(selection.Provider))
            {
                var accepted = await _dialogs.ShowDialogAsync<AiPrivacyDialogViewModel>(
                    AiSettingKeys.ProviderDisplayName(selection.Provider));
                if (!accepted) return;
                await _appSettings.SetAsync(_user.UserId,
                    AiSettingKeys.PrivacyKey(selection.Provider), "true");
            }

            var lines = string.Join("\n", _benchmarkResult.Indicators
                .Select(i => $"- {i.Label} : percentile {Math.Round(i.Percentile)} ({i.BandLabel})"));
            var userText = "Résultats agrégés (aucun nom) :\n"
                           + string.Join("\n", BenchmarkSentences)
                           + "\nIndicateurs :\n" + lines;
            const string system = "Tu reformules des résultats sportifs agrégés en un court texte français motivant (3 à 5 phrases, sans chiffres inventés, sans nom de personne).";
            var model = await _aiFactory.GetModelAsync(selection.Provider);
            var request = new AiRequest(model, system, userText, [], 500);
            try
            {
                AiText = (await selection.Client.SendAsync(request)).Trim();
            }
            catch (AiApiException ex) when (ex.Retryable && selection.FallbackClient != null
                                             && selection.FallbackProvider.HasValue)
            {
                if (!await _aiFactory.PrivacyAcceptedAsync(selection.FallbackProvider.Value)) throw;
                var fallbackModel = await _aiFactory.GetModelAsync(selection.FallbackProvider.Value);
                AiText = (await selection.FallbackClient.SendAsync(
                    new AiRequest(fallbackModel, system, userText, [], 500))).Trim();
            }
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Mes comparaisons", "Reformulation IA impossible : " + ex.Message);
        }
        finally { AiBusy = false; }
    }

    [RelayCommand]
    private async Task ListenBenchmarkAsync()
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
            .Select((s, i) => new SpeechSegment($"benchmark-{i}", s)).ToList());
    }

    private async Task LoadGoalsAsync(Guid playerId)
    {
        GoalRows.Clear();
        try
        {
            foreach (var goal in await _career.GetGoalsAsync(playerId))
                GoalRows.Add(new MyGoalRow(goal, SaveGoalAsync));
        }
        catch { /* onglet sans objectifs si acces refuse */ }
    }

    private async Task SaveGoalAsync(CareerGoal goal) => await _career.SaveGoalAsync(goal);

    private async Task LoadVideosAsync(Guid playerId)
    {
        VideoRows.Clear();
        HasVideos = false;
        try
        {
            foreach (var item in await _videos.ListForPlayerAsync(playerId))
                VideoRows.Add(new VideoCardRow(item));
            HasVideos = VideoRows.Count > 0;
        }
        catch { /* onglet vide si acces refuse */ }
    }

    [RelayCommand]
    private void OpenVideo(VideoCardRow? row)
    {
        if (row != null) _nav.NavigateTo<VideoPlayerViewModel>(row.Item.Id);
    }

    private async Task LoadPlayerPollsAsync()
    {
        PollRows.Clear();
        HasPolls = false;
        try
        {
            foreach (var poll in await _polls.GetVisibleForCurrentPlayerAsync())
                PollRows.Add(new PlayerPollRow(
                    poll.Question,
                    poll.IsAnonymous ? "Sondage anonyme · résultats publiés" : "Sondage du staff · résultats publiés",
                    poll.ConsensusText,
                    poll.Results));
            HasPolls = PollRows.Count > 0;
        }
        catch { /* onglet vide si acces refuse */ }
    }

    private async Task LoadNotificationsAsync()
    {
        NotificationRows.Clear();
        HasNotifications = false;
        try
        {
            foreach (var n in (await _notifications.GetForUserAsync()).Take(30))
                NotificationRows.Add(new PlayerNotificationRow(
                    n.Id, n.Title, n.Body,
                    n.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", Fr),
                    n.ReadAt == null));
            HasNotifications = NotificationRows.Count > 0;
        }
        catch { /* onglet vide si acces refuse */ }
    }

    [RelayCommand]
    private async Task MarkNotificationReadAsync(PlayerNotificationRow? row)
    {
        if (row == null) return;
        try
        {
            await _notifications.MarkReadAsync(row.Id);
            await LoadNotificationsAsync();
        }
        catch { /* la liste se recharge au prochain affichage */ }
    }

    // Onglet Mon equipe : uniquement la prochaine composition publiee
    // contenant le joueur, ses seances et les strategies publiees pour lui
    private async Task LoadMyTeamAsync()
    {
        HasMyTeam = false;
        MyTeamPitchSlots = Array.Empty<PitchSlotView>();
        MySessionLines = Array.Empty<string>();
        MyStrategyLines = Array.Empty<string>();
        if (_user.PlayerId == null) return;
        MyPlayerId = _user.PlayerId;

        try
        {
            var today = DateTime.Today;
            var lineups = await _lineupsSvc.GetVisibleAsync();
            var next = lineups
                .Where(l => l.Status == LineupStatus.Published)
                .OrderBy(l => l.MatchDate.HasValue && l.MatchDate.Value.Date >= today ? 0 : 1)
                .ThenBy(l => l.MatchDate ?? DateTime.MaxValue)
                .ThenByDescending(l => l.PublishedAt ?? DateTime.MinValue)
                .FirstOrDefault();
            if (next != null)
            {
                HasMyTeam = true;
                var formation = FormationLibrary.Get(next.Formation);
                MyTeamTitleText = (next.Opponent != null
                        ? $"Prochain match contre {next.Opponent}"
                        : "Prochaine composition publiée")
                    + (next.MatchDate.HasValue ? $" · {next.MatchDate.Value:dd/MM/yyyy}" : "")
                    + $" · {formation.Label} · {next.Name}";
                MyTeamPitchSlots = next.Slots.Where(s => s.IsStarter)
                    .Select(s => new PitchSlotView(
                        s.SlotIndex, Labels.Position(s.Position), s.X, s.Y,
                        s.PlayerId, s.PlayerName, null, s.Availability, null, s.IsCaptain))
                    .ToList();

                var own = next.Slots.FirstOrDefault(s => s.PlayerId == _user.PlayerId.Value);
                MyPositionText = own == null
                    ? ""
                    : $"Votre position : {Labels.Position(own.Position)}"
                      + (own.IsStarter ? " (titulaire)" : " (remplaçant)")
                      + (own.IsCaptain ? " — capitaine" : "");
                MyInstructionText = own != null && !string.IsNullOrWhiteSpace(own.Instruction)
                    ? $"Consigne : {own.Instruction}"
                    : "Consigne : aucune consigne particulière.";
                var benchNames = next.Slots.Where(s => !s.IsStarter && s.PlayerName != null)
                    .Select(s => s.PlayerName!);
                MyBenchText = "Remplaçants : "
                              + (benchNames.Any() ? string.Join(", ", benchNames) : "aucun");
            }

            var sessions = await _tacticsSvc.GetSessionsAsync(today, today.AddDays(30));
            MySessionLines = sessions
                .Select(s => $"{s.Date:dd/MM/yyyy} · {s.Title}")
                .ToList();
            var strategies = await _tacticsSvc.GetStrategiesAsync();
            MyStrategyLines = strategies.Select(s => s.Title).ToList();
        }
        catch { HasMyTeam = false; }
    }

    // Statut du canal Telegram pour le compte courant
    private async Task LoadTelegramStatusAsync()
    {
        try
        {
            TelegramConfigured = await _link.IsConfiguredAsync();
            IsTelegramLinked = await _link.IsLinkedAsync(_user.UserId);
            TelegramStatusText = !TelegramConfigured
                ? "Aucun bot Telegram n'est configuré. Un administrateur doit le renseigner dans Paramètres > Intégrations."
                : IsTelegramLinked
                    ? "Votre compte Telegram est lié : vous recevrez aussi les notifications dans Telegram."
                    : "Liez votre compte Telegram pour recevoir aussi les notifications dans l'application Telegram.";
        }
        catch (Exception ex)
        {
            TelegramConfigured = false;
            IsTelegramLinked = false;
            TelegramStatusText = "Liaison Telegram indisponible : " + TelegramRedaction.Redact(ex.Message);
        }
        finally
        {
            OnPropertyChanged(nameof(CanLinkTelegram));
            OnPropertyChanged(nameof(CanUnlinkTelegram));
        }
    }

    [RelayCommand]
    private async Task LinkTelegramAsync()
    {
        if (!TelegramConfigured)
        {
            _dialogs.ShowMessage("Telegram",
                "Aucun bot Telegram n'est configuré. Contactez un administrateur (Paramètres > Intégrations).");
            return;
        }

        await _dialogs.ShowDialogAsync<TelegramLinkDialogViewModel>(
            new TelegramLinkTarget(_user.UserId, _user.CurrentUser?.DisplayName ?? "Mon compte"));
        await LoadTelegramStatusAsync();
    }

    [RelayCommand]
    private async Task UnlinkTelegramAsync()
    {
        if (!_dialogs.Confirm("Délier votre compte Telegram ?")) return;
        try
        {
            TelegramBusy = true;
            await _link.UnlinkAsync(_user.UserId);
            await LoadTelegramStatusAsync();
        }
        catch (Exception ex)
        {
            TelegramStatusText = "Déliaison impossible : " + TelegramRedaction.Redact(ex.Message);
        }
        finally { TelegramBusy = false; }
    }

    // ===== Lecture vocale =====

    private async Task LoadSpeechSettingAsync()
    {
        try
        {
            FrenchVoices = _speech.FrenchVoices;
            SelectedVoice ??= FrenchVoices.FirstOrDefault();
            var raw = _user.UserId == Guid.Empty
                ? null
                : await _appSettings.GetAsync(_user.UserId, SpeechSettingKeys.Enabled);
            _loadingSpeech = true;
            SpeechEnabled = raw == null || raw == "true";
            _loadingSpeech = false;
        }
        catch { SpeechEnabled = true; }
    }

    partial void OnSpeechEnabledChanged(bool value)
    {
        if (!_loadingSpeech && _user.UserId != Guid.Empty)
            _ = _appSettings.SetAsync(_user.UserId, SpeechSettingKeys.Enabled, value ? "true" : "false");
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

// Objectif du joueur dans son portail : curseur de progression + enregistrement
public partial class MyGoalRow : ObservableObject
{
    private static readonly System.Globalization.CultureInfo Fr = Labels.Culture;
    private readonly CareerGoal _goal;
    private readonly Func<CareerGoal, Task> _save;

    [ObservableProperty] private int _progress;
    [ObservableProperty] private bool _isSaving;
    [ObservableProperty] private string _feedback = "";

    public MyGoalRow(CareerGoal goal, Func<CareerGoal, Task> save)
    {
        _goal = goal;
        _save = save;
        _progress = Math.Clamp(goal.Progress, 0, 100);
    }

    public string Title => _goal.Title;
    public string Detail => $"{CategoryText(_goal.Category)} · échéance {_goal.TargetDate:dd/MM/yyyy}";
    public bool IsEditable => _goal.Status != GoalStatus.Abandoned;

    public string StatusText => _goal.Status switch
    {
        GoalStatus.Achieved => "Atteint",
        GoalStatus.Abandoned => "Abandonné",
        _ => "En cours"
    };

    [RelayCommand]
    private async Task SaveAsync()
    {
        IsSaving = true;
        Feedback = "";
        try
        {
            _goal.Progress = Math.Clamp(Progress, 0, 100);
            if (_goal.Progress >= 100 && _goal.Status != GoalStatus.Abandoned)
                _goal.Status = GoalStatus.Achieved;
            else if (_goal.Status == GoalStatus.Achieved && _goal.Progress < 100)
                _goal.Status = GoalStatus.InProgress;
            await _save(_goal);
            Feedback = "Progression enregistrée";
            OnPropertyChanged(nameof(StatusText));
        }
        catch (Exception ex)
        {
            Feedback = "Enregistrement impossible : " + ex.Message;
        }
        finally { IsSaving = false; }
    }

    private static string CategoryText(GoalCategory c) => c switch
    {
        GoalCategory.Sporting => "Sportif",
        GoalCategory.Physical => "Physique",
        GoalCategory.Education => "Formation",
        _ => "Contrat"
    };
}

// Sondage publie au joueur : question et resultats agreges (jamais de votant)
public sealed record PlayerPollRow(
    string Question,
    string MetaText,
    string ConsensusText,
    IReadOnlyList<PollOptionResult> Results);

// Notification du joueur dans son onglet Notifications
public sealed record PlayerNotificationRow(
    Guid Id,
    string Title,
    string Body,
    string DateText,
    bool IsUnread);
