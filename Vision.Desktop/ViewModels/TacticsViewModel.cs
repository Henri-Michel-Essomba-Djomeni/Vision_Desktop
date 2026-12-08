using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Tactics;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Choix de formation dans la liste deroulante (libelle lisible)
public sealed record FormationOption(FormationCode Code, string Label);

// Filtre du panneau par poste (tous les postes par defaut)
public sealed record PositionFilterOption(Position? Position, string Label);

// Choix de visibilite d'une strategie (libelles francais de l'ecran)
public sealed record VisibilityOption(StrategyVisibility Value, string Label);

// Choix de type de seance (libelles francais de l'ecran)
public sealed record SessionTypeOption(TrainingType Value, string Label);

// Ligne du panneau des joueurs : score, disponibilite, deja place ou non
public partial class TacticsPlayerRow : ObservableObject
{
    public TacticsPlayerRow(LineupPlayerInfo info)
    {
        Id = info.Id;
        FullName = info.FullName;
        Initials = Mappers.Initials(info.FullName);
        PositionLabel = Labels.Position(info.Position);
        TalentText = Math.Round(info.TalentScore).ToString("0");
        Availability = info.Availability;
        AvailabilityText = info.AvailabilityReason;
        AvailabilityKind = info.Availability switch
        {
            AvailabilityStatus.Unavailable => BadgeKind.Danger,
            AvailabilityStatus.Reserve => BadgeKind.Warning,
            _ => BadgeKind.Success
        };
    }

    public Guid Id { get; }
    public string FullName { get; }
    public string Initials { get; }
    public string PositionLabel { get; }
    public string TalentText { get; }
    public AvailabilityStatus Availability { get; }
    public string AvailabilityText { get; }
    public BadgeKind AvailabilityKind { get; }

    public string AvailabilityLabel => Availability switch
    {
        AvailabilityStatus.Unavailable => "Indisponible",
        AvailabilityStatus.Reserve => "Réserve",
        _ => "Disponible"
    };

    [ObservableProperty] private bool _isPlaced;
}

// Poste du terrain ou du banc, editable depuis l'ecran tactique
public partial class PitchSlotRow : ObservableObject
{
    public PitchSlotRow(int slotIndex, Position position, double x, double y, bool isStarter)
    {
        SlotIndex = slotIndex;
        Position = position;
        X = x;
        Y = y;
        IsStarter = isStarter;
    }

    public int SlotIndex { get; }
    public Position Position { get; }
    public double X { get; }
    public double Y { get; }
    public bool IsStarter { get; }
    public string PositionLabel => Labels.Position(Position);

    [ObservableProperty] private Guid? _playerId;
    [ObservableProperty] private string? _playerName;
    [ObservableProperty] private double? _talentScore;
    [ObservableProperty] private AvailabilityStatus? _availability;
    [ObservableProperty] private string? _availabilityText;
    [ObservableProperty] private bool _isCaptain;
    [ObservableProperty] private string _instruction = "";

    public EditorSlot ToEditorSlot() => new(SlotIndex, Position, PlayerId, IsCaptain, IsStarter);

    public PitchSlotView ToPitchView() => new(
        SlotIndex, PositionLabel, X, Y, PlayerId, PlayerName, TalentScore,
        Availability, AvailabilityText, IsCaptain);
}

// Ligne de comparaison de deux compositions (ecart surligne en orange)
public sealed record ComparisonSlotRow(string PositionLabel, string CurrentName, string OtherName, bool Different)
{
    public Brush Brush => Different
        ? Res("Brush.Warning", Brushes.Orange)
        : Res("Brush.TextMuted", Brushes.Gray);

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;
}

// Ligne de strategie affichee (onglet Strategies)
public sealed record StrategyRow(StrategyInfo Info)
{
    public string Title => Info.Title;
    public string MetaText =>
        (Info.Visibility == StrategyVisibility.Squad ? "Effectif" : "Staff")
        + (Info.PublishedAt.HasValue ? " · publiée" : " · non publiée")
        + (Info.MatchDate.HasValue ? $" · match le {Info.MatchDate.Value:dd/MM/yyyy}" : "");
    public bool IsPublished => Info.PublishedAt.HasValue;
}

// Ligne de seance affichee (onglet Seances)
public sealed record TrainingSessionRow(TrainingSessionInfo Info)
{
    public string Title => Info.Title;
    public string MetaText =>
        $"{Info.Date:dd/MM/yyyy} · {TrainingTypeLabel(Info.Type)} · {string.Join(", ", Info.TargetPositions.Select(Labels.Position))}";

    private static string TrainingTypeLabel(TrainingType type) => type switch
    {
        TrainingType.Physical => "Physique",
        TrainingType.Technical => "Technique",
        TrainingType.Recovery => "Récupération",
        _ => "Tactique"
    };
}

// Case a cocher de poste cible pour une seance
public partial class PositionCheckRow : ObservableObject
{
    public PositionCheckRow(Position position)
    {
        Position = position;
        Label = Labels.Position(position);
    }

    public Position Position { get; }
    public string Label { get; }

    [ObservableProperty] private bool _isChecked;
}

// Ecran Tactique : terrain glisser-deposer, panneau de joueurs de la portee,
// proposition automatique, compositions sauvegardees, publication notifiee,
// exports image/PDF, strategies et seances. La logique de placement est
// deleguee a LineupEditor (pur, teste) ; rien n'est enregistre automatiquement.
public partial class TacticsViewModel : ViewModelBase
{
    private static readonly CultureInfo Fr = Labels.Culture;
    private readonly ILineupService _lineups;
    private readonly ITacticsService _tactics;
    private readonly ITacticsExportService _export;
    private readonly IDialogService _dialogs;
    private readonly IFileDialogService _files;
    private readonly ISessionService _session;

    private List<LineupPlayerInfo> _allPlayers = [];
    private bool _loading;

    public IReadOnlyList<FormationOption> FormationOptions { get; } =
        FormationLibrary.All.Select(f => new FormationOption(f.Code, f.Label)).ToList();

    public ObservableCollection<PositionFilterOption> PositionFilters { get; } =
    [
        new(null, "Tous les postes"),
        ..Enum.GetValues<Position>().Select(p => new PositionFilterOption(p, Labels.Position(p)))
    ];

    [ObservableProperty] private FormationOption? _selectedFormation;
    [ObservableProperty] private Guid? _currentLineupId;
    [ObservableProperty] private LineupStatus? _currentStatus;
    [ObservableProperty] private string _lineupName = "";
    [ObservableProperty] private string _opponentText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMatchDate))] private DateTime? _matchDate;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _canPublish;

    public bool HasMatchDate => MatchDate.HasValue;
    public string StatusLabel => CurrentStatus switch
    {
        LineupStatus.Published => "Publiée",
        LineupStatus.Proposal => "Proposition",
        LineupStatus.Draft => "Brouillon",
        _ => "Nouvelle"
    };

    public ObservableCollection<PitchSlotRow> Slots { get; } = new();
    [ObservableProperty] private IReadOnlyList<PitchSlotView> _pitchSlots = Array.Empty<PitchSlotView>();
    [ObservableProperty] private int _selectedSlotIndex = -1;
    [ObservableProperty] private string _selectedSlotTitle = "Aucun poste sélectionné";
    [ObservableProperty] private string _slotInstruction = "";
    [ObservableProperty] private bool _selectedIsCaptain;
    public bool HasSelectedSlot => SelectedSlotIndex >= 0;

    public ObservableCollection<TacticsPlayerRow> PanelPlayers { get; } = new();
    [ObservableProperty] private bool _hasPanelPlayers;
    [ObservableProperty] private IReadOnlyList<PitchSlotRow> _benchSlotRows = Array.Empty<PitchSlotRow>();
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private PositionFilterOption? _selectedPositionFilter;

    public ObservableCollection<LineupInfo> SavedLineups { get; } = new();
    [ObservableProperty] private LineupInfo? _selectedSavedLineup;
    [ObservableProperty] private LineupInfo? _compareWith;
    [ObservableProperty] private string _comparisonSummary = "";
    public ObservableCollection<ComparisonSlotRow> ComparisonRows { get; } = new();

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasValidatorErrors))]
    private IReadOnlyList<string> _validatorErrors = Array.Empty<string>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasValidatorWarnings))]
    private IReadOnlyList<string> _validatorWarnings = Array.Empty<string>();
    public bool HasValidatorErrors => ValidatorErrors.Count > 0;
    public bool HasValidatorWarnings => ValidatorWarnings.Count > 0;

    [ObservableProperty] private string _lineScoresText = "";
    public ObservableCollection<string> ProposalLines { get; } = new();
    [ObservableProperty] private bool _hasProposal;

    // --- Strategies ---
    [ObservableProperty] private string _strategyTitle = "";
    [ObservableProperty] private string _strategyContent = "";
    [ObservableProperty] private DateTime? _strategyMatchDate;
    [ObservableProperty] private bool _strategyPublish;
    [ObservableProperty] private LineupInfo? _strategyLineup;
    public ObservableCollection<StrategyRow> StrategyRows { get; } = new();
    public IReadOnlyList<VisibilityOption> StrategyVisibilityOptions { get; } =
        [new(StrategyVisibility.Staff, "Staff"), new(StrategyVisibility.Squad, "Effectif")];
    [ObservableProperty] private VisibilityOption? _selectedStrategyVisibilityOption;

    // --- Seances ---
    [ObservableProperty] private DateTime? _sessionDate;
    [ObservableProperty] private string _sessionTitle = "";
    [ObservableProperty] private string _sessionDetails = "";
    public IReadOnlyList<SessionTypeOption> SessionTypeOptions { get; } =
    [
        new(TrainingType.Tactical, "Tactique"),
        new(TrainingType.Physical, "Physique"),
        new(TrainingType.Technical, "Technique"),
        new(TrainingType.Recovery, "Récupération")
    ];
    [ObservableProperty] private SessionTypeOption? _selectedSessionTypeOption;
    public IReadOnlyList<PositionCheckRow> SessionTargets { get; } =
        Enum.GetValues<Position>().Select(p => new PositionCheckRow(p)).ToList();
    public ObservableCollection<TrainingSessionRow> SessionRows { get; } = new();

    // Demande d'export image du terrain vers la vue (rendu du controle)
    public event EventHandler<string>? PitchImageExportRequested;

    public TacticsViewModel(ILineupService lineups, ITacticsService tactics, ITacticsExportService export,
        IDialogService dialogs, IFileDialogService files, ISessionService session)
    {
        _lineups = lineups;
        _tactics = tactics;
        _export = export;
        _dialogs = dialogs;
        _files = files;
        _session = session;
        Title = "Tactique";
        CanPublish = session.CurrentUser?.Role is UserRole.Admin or UserRole.HeadCoach;
        SelectedFormation = FormationOptions[0];
        SelectedPositionFilter = PositionFilters[0];
        SelectedStrategyVisibilityOption = StrategyVisibilityOptions[0];
        SelectedSessionTypeOption = SessionTypeOptions[0];
        ResetPitch(FormationLibrary.Get(FormationCode.Four333));
    }

    public override async Task InitializeAsync(object? parameter) => await LoadAllAsync();

    private async Task LoadAllAsync()
    {
        try
        {
            IsBusy = true;
            await LoadPlayersAsync();
            await LoadSavedLineupsAsync();
            await LoadStrategiesAsync();
            await LoadSessionsAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
        finally { IsBusy = false; }
    }

    // ===== Panneau des joueurs =====

    private async Task LoadPlayersAsync()
    {
        try
        {
            _allPlayers = (await _lineups.GetAvailablePlayersAsync()).ToList();
        }
        catch { _allPlayers = []; }
        FilterPanel();
        RefreshSlotDisplays();
    }

    partial void OnSearchTextChanged(string value) => FilterPanel();

    partial void OnSelectedPositionFilterChanged(PositionFilterOption? value) => FilterPanel();

    private void FilterPanel()
    {
        var search = (SearchText ?? "").Trim();
        var position = SelectedPositionFilter?.Position;
        PanelPlayers.Clear();
        foreach (var player in _allPlayers
                     .Where(p => position == null || p.Position == position || p.SecondaryPosition == position)
                     .Where(p => search.Length == 0
                                 || p.FullName.Contains(search, StringComparison.OrdinalIgnoreCase)))
        {
            PanelPlayers.Add(new TacticsPlayerRow(player)
            {
                IsPlaced = Slots.Any(s => s.PlayerId == player.Id)
            });
        }
        HasPanelPlayers = PanelPlayers.Count > 0;
    }

    private void RefreshPanelPlaced()
    {
        foreach (var row in PanelPlayers)
            row.IsPlaced = Slots.Any(s => s.PlayerId == row.Id);
    }

    // ===== Terrain : placement via LineupEditor =====

    public void SelectSlot(int slotIndex)
    {
        SelectedSlotIndex = slotIndex;
        RefreshSelection();
        RefreshPitchViews();
    }

    public void PlacePlayer(int slotIndex, Guid playerId)
    {
        ApplyEditor(LineupEditor.Place(EditorSlots(), slotIndex, playerId));
        SelectSlot(slotIndex);
    }

    public void RemovePlayer(int slotIndex)
    {
        ApplyEditor(LineupEditor.Remove(EditorSlots(), slotIndex));
        RefreshSelection();
    }

    public void SetCaptain(int slotIndex)
    {
        ApplyEditor(LineupEditor.SetCaptain(EditorSlots(), slotIndex));
        RefreshSelection();
        RefreshPitchViews();
    }

    private IReadOnlyList<EditorSlot> EditorSlots() => Slots.Select(s => s.ToEditorSlot()).ToList();

    private void ApplyEditor(IReadOnlyList<EditorSlot> editorSlots)
    {
        foreach (var row in Slots)
        {
            var edited = editorSlots.FirstOrDefault(s => s.SlotIndex == row.SlotIndex);
            if (edited == null) continue;
            row.PlayerId = edited.PlayerId;
            row.IsCaptain = edited.IsCaptain;
        }
        RefreshSlotDisplays();
        RefreshPitchViews();
        RefreshPanelPlaced();
        RefreshValidation();
    }

    private void RefreshSlotDisplays()
    {
        var byId = _allPlayers.ToDictionary(p => p.Id);
        foreach (var row in Slots)
        {
            if (row.PlayerId.HasValue && byId.TryGetValue(row.PlayerId.Value, out var info))
            {
                row.PlayerName = info.FullName;
                row.TalentScore = info.TalentScore;
                row.Availability = info.Availability;
                row.AvailabilityText = info.AvailabilityReason;
            }
            else
            {
                row.PlayerName = null;
                row.TalentScore = null;
                row.Availability = null;
                row.AvailabilityText = null;
                row.IsCaptain = false;
            }
        }
    }

    private void RefreshPitchViews()
    {
        PitchSlots = Slots.Where(s => s.IsStarter).Select(s => s.ToPitchView()).ToList();
        BenchSlotRows = Slots.Where(s => !s.IsStarter).OrderBy(s => s.SlotIndex).ToList();
    }

    [RelayCommand]
    private void RemoveSelectedPlayer()
    {
        if (SelectedSlotIndex >= 0) RemovePlayer(SelectedSlotIndex);
    }

    private PitchSlotRow? SelectedRow() =>
        Slots.FirstOrDefault(s => s.SlotIndex == SelectedSlotIndex);

    private void RefreshSelection()
    {
        var row = SelectedRow();
        _loading = true;
        try
        {
            SelectedSlotTitle = row == null
                ? "Aucun poste sélectionné"
                : $"Poste sélectionné : {row.PositionLabel}{(row.IsStarter ? "" : " (remplaçant)")}";
            SlotInstruction = row?.Instruction ?? "";
            SelectedIsCaptain = row?.IsCaptain ?? false;
        }
        finally { _loading = false; }
        OnPropertyChanged(nameof(HasSelectedSlot));
    }

    partial void OnSlotInstructionChanged(string value)
    {
        if (_loading) return;
        var row = SelectedRow();
        if (row == null) return;
        row.Instruction = value.Length > 200 ? value[..200] : value;
    }

    partial void OnSelectedIsCaptainChanged(bool value)
    {
        if (_loading) return;
        if (value) SetCaptain(SelectedSlotIndex);
        else
        {
            var row = SelectedRow();
            if (row != null) row.IsCaptain = false;
            RefreshPitchViews();
        }
    }

    // ===== Formation et compositions =====

    partial void OnSelectedFormationChanged(FormationOption? value)
    {
        if (_loading || value == null) return;
        // Nouvelle composition sur la formation choisie (postes reinitialises)
        CurrentLineupId = null;
        CurrentStatus = null;
        OnPropertyChanged(nameof(StatusLabel));
        ResetPitch(FormationLibrary.Get(value.Code));
        SelectedSlotIndex = -1;
        RefreshSelection();
    }

    private void ResetPitch(Formation formation)
    {
        Slots.Clear();
        foreach (var slot in formation.Starters)
            Slots.Add(new PitchSlotRow(slot.Index, slot.Position, slot.X, slot.Y, true));
        for (var i = 0; i < formation.BenchPositions.Count; i++)
        {
            Slots.Add(new PitchSlotRow(
                11 + i,
                formation.BenchPositions[i],
                formation.BenchPositions.Count == 1 ? 0.5 : 0.1 + 0.8 * i / (formation.BenchPositions.Count - 1),
                0.95,
                false));
        }
        RefreshPitchViews();
        RefreshValidation();
    }

    private async Task LoadSavedLineupsAsync()
    {
        try
        {
            var saved = await _lineups.GetVisibleAsync();
            _loading = true;
            SavedLineups.Clear();
            foreach (var lineup in saved) SavedLineups.Add(lineup);
            _loading = false;
        }
        catch { _loading = false; }
    }

    partial void OnSelectedSavedLineupChanged(LineupInfo? value)
    {
        if (_loading || value == null) return;
        _ = LoadLineupAsync(value);
    }

    private async Task LoadLineupAsync(LineupInfo info)
    {
        _loading = true;
        try
        {
            CurrentLineupId = info.Id;
            CurrentStatus = info.Status;
            LineupName = info.Name;
            OpponentText = info.Opponent ?? "";
            MatchDate = info.MatchDate;
            SelectedFormation = FormationOptions.FirstOrDefault(o => o.Code == info.Formation)
                                ?? FormationOptions[0];
            Slots.Clear();
            foreach (var slot in info.Slots.OrderBy(s => s.SlotIndex))
            {
                Slots.Add(new PitchSlotRow(slot.SlotIndex, slot.Position, slot.X, slot.Y, slot.IsStarter)
                {
                    PlayerId = slot.PlayerId,
                    PlayerName = slot.PlayerName,
                    TalentScore = slot.PlayerId.HasValue
                        ? _allPlayers.FirstOrDefault(p => p.Id == slot.PlayerId.Value)?.TalentScore
                        : null,
                    Availability = slot.Availability,
                    IsCaptain = slot.IsCaptain,
                    Instruction = slot.Instruction ?? ""
                });
            }
            SelectedSlotIndex = -1;
            ProposalLines.Clear();
            HasProposal = false;
            RefreshSelection();
            RefreshPitchViews();
            OnPropertyChanged(nameof(StatusLabel));
        }
        finally { _loading = false; }
        RefreshPanelPlaced();
        RefreshValidation();
        StatusMessage = "";
    }

    [RelayCommand]
    private void NewLineup()
    {
        _loading = true;
        try
        {
            CurrentLineupId = null;
            CurrentStatus = null;
            LineupName = "";
            OpponentText = "";
            MatchDate = null;
            SelectedSavedLineup = null;
        }
        finally { _loading = false; }
        OnPropertyChanged(nameof(StatusLabel));
        ResetPitch(FormationLibrary.Get(SelectedFormation?.Code ?? FormationCode.Four333));
        SelectedSlotIndex = -1;
        RefreshSelection();
        ProposalLines.Clear();
        HasProposal = false;
        StatusMessage = "Nouvelle composition (non enregistrée).";
    }

    [RelayCommand]
    private async Task SaveLineupAsync()
    {
        if (string.IsNullOrWhiteSpace(LineupName))
        {
            _dialogs.ShowMessage("Tactique", "Donnez un nom à la composition avant d'enregistrer.");
            return;
        }

        try
        {
            var request = new LineupCreateRequest(
                LineupName, SelectedFormation?.Code ?? FormationCode.Four333,
                string.IsNullOrWhiteSpace(OpponentText) ? null : OpponentText.Trim(),
                MatchDate, null);
            var id = CurrentLineupId;
            if (id == null)
            {
                var created = await _lineups.CreateAsync(request);
                id = created.Id;
                CurrentLineupId = id;
                CurrentStatus = created.Status;
            }
            else
            {
                await _lineups.UpdateMetaAsync(id.Value, request);
            }

            await _lineups.UpdateSlotsAsync(id.Value,
                Slots.Select(s => new LineupSlotUpdate(s.SlotIndex, s.PlayerId, s.IsCaptain, s.Instruction)).ToList());
            OnPropertyChanged(nameof(StatusLabel));
            await LoadSavedLineupsAsync();
            _loading = true;
            SelectedSavedLineup = SavedLineups.FirstOrDefault(l => l.Id == id);
            _loading = false;
            StatusMessage = "Composition enregistrée.";
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Tactique", ex.Message);
        }
    }

    [RelayCommand]
    private async Task DuplicateLineupAsync()
    {
        if (CurrentLineupId == null)
        {
            _dialogs.ShowMessage("Tactique", "Enregistrez d'abord la composition avant de la dupliquer.");
            return;
        }

        try
        {
            var copy = await _lineups.CreateAsync(new LineupCreateRequest(
                LineupName + " (copie)", SelectedFormation?.Code ?? FormationCode.Four333,
                string.IsNullOrWhiteSpace(OpponentText) ? null : OpponentText.Trim(), MatchDate, null));
            await _lineups.UpdateSlotsAsync(copy.Id,
                Slots.Select(s => new LineupSlotUpdate(s.SlotIndex, s.PlayerId, s.IsCaptain, s.Instruction)).ToList());
            await LoadSavedLineupsAsync();
            _loading = true;
            SelectedSavedLineup = SavedLineups.FirstOrDefault(l => l.Id == copy.Id);
            _loading = false;
            if (SelectedSavedLineup != null) await LoadLineupAsync(SelectedSavedLineup);
            StatusMessage = "Composition dupliquée.";
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Tactique", ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteLineupAsync()
    {
        if (CurrentLineupId == null) return;
        if (!_dialogs.Confirm("Supprimer cette composition et ses postes ?")) return;
        try
        {
            await _lineups.DeleteAsync(CurrentLineupId.Value);
            await LoadSavedLineupsAsync();
            NewLineup();
            StatusMessage = "Composition supprimée.";
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Tactique", ex.Message);
        }
    }

    // ===== Proposition automatique =====

    [RelayCommand]
    private async Task ProposeLineupAsync()
    {
        try
        {
            var suggestion = await _lineups.SuggestPlayersAsync(
                SelectedFormation?.Code ?? FormationCode.Four333);
            ApplyEditor(LineupEditor.ApplySuggestion(EditorSlots(), suggestion));
            ProposalLines.Clear();
            foreach (var slot in suggestion.Starters)
            {
                var name = slot.PlayerId.HasValue ? NameOf(slot.PlayerId.Value) : "—";
                ProposalLines.Add(
                    $"{Labels.Position(slot.Position)} · {name} — {slot.Justification}");
            }
            HasProposal = true;
            StatusMessage = "Proposition appliquée au terrain (non enregistrée).";
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Tactique", ex.Message);
        }
    }

    private string NameOf(Guid playerId) =>
        _allPlayers.FirstOrDefault(p => p.Id == playerId)?.FullName ?? "—";

    // ===== Publication =====

    [RelayCommand]
    private async Task PublishLineupAsync()
    {
        try
        {
            if (CurrentLineupId == null)
                await SaveLineupAsync();
            if (CurrentLineupId == null) return;

            var preview = await _lineups.GetPublishPreviewAsync(CurrentLineupId.Value);
            var confirmed = await _dialogs.ShowDialogAsync<PublishLineupDialogViewModel>(preview);
            if (!confirmed) return;

            var published = await _lineups.PublishAsync(CurrentLineupId.Value);
            CurrentStatus = published.Status;
            OnPropertyChanged(nameof(StatusLabel));
            await LoadSavedLineupsAsync();
            StatusMessage = "Composition publiée à l'équipe.";
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Tactique", ex.Message);
        }
    }

    // ===== Validation et scores =====

    private void RefreshValidation()
    {
        var assignments = Slots.Where(s => s.IsStarter)
            .Select(s => new SlotAssignment(s.SlotIndex, s.Position, s.PlayerId, s.IsCaptain))
            .ToList();
        var availability = _allPlayers.ToDictionary(
            p => p.Id, p => p.Availability);
        var validation = LineupValidator.Validate(assignments, availability);
        ValidatorErrors = validation.Errors;
        ValidatorWarnings = validation.Warnings;

        var scores = LineupComparer.Scores(Slots.Where(s => s.IsStarter && s.PlayerId.HasValue)
            .Select(s => new LineupSlotScore(s.Position, s.TalentScore ?? 0)).ToList());
        LineScoresText =
            $"Défense {scores.Defense:0} · Milieu {scores.Midfield:0} · Attaque {scores.Attack:0} · Global {scores.Overall:0}";
        RefreshComparison();
    }

    partial void OnCompareWithChanged(LineupInfo? value) => RefreshComparison();

    private void RefreshComparison()
    {
        ComparisonRows.Clear();
        ComparisonSummary = "";
        if (CompareWith == null) return;

        var otherScores = LineupComparer.Scores(CompareWith.Slots
            .Where(s => s.IsStarter && s.PlayerId.HasValue)
            .Select(s => new LineupSlotScore(
                s.Position,
                _allPlayers.FirstOrDefault(p => p.Id == s.PlayerId!.Value)?.TalentScore ?? 0))
            .ToList());
        ComparisonSummary =
            $"Autre composition : Défense {otherScores.Defense:0} · Milieu {otherScores.Midfield:0} · Attaque {otherScores.Attack:0} · Global {otherScores.Overall:0}";

        foreach (var slot in Slots.Where(s => s.IsStarter).OrderBy(s => s.SlotIndex))
        {
            var other = CompareWith.Slots.FirstOrDefault(s => s.SlotIndex == slot.SlotIndex);
            ComparisonRows.Add(new ComparisonSlotRow(
                slot.PositionLabel,
                slot.PlayerName ?? "—",
                other?.PlayerName ?? "—",
                slot.PlayerId != other?.PlayerId));
        }
    }

    // ===== Exports =====

    [RelayCommand]
    private void ExportImage()
    {
        var path = _files.PickSaveFile("composition.png", "Images PNG (*.png)|*.png");
        if (string.IsNullOrWhiteSpace(path)) return;
        PitchImageExportRequested?.Invoke(this, path);
        StatusMessage = "Image exportée.";
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (CurrentLineupId == null)
        {
            _dialogs.ShowMessage("Tactique",
                "Enregistrez d'abord la composition pour l'exporter en PDF.");
            return;
        }

        var path = _files.PickSaveFile("composition.pdf", "Fichiers PDF (*.pdf)|*.pdf");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            await _export.ExportPdfAsync(CurrentLineupId.Value, path);
            _dialogs.ShowExportResult("Export PDF", path);
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Tactique", "Export impossible : " + ex.Message);
        }
    }

    // ===== Strategies =====

    private async Task LoadStrategiesAsync()
    {
        StrategyRows.Clear();
        try
        {
            foreach (var info in await _tactics.GetStrategiesAsync())
                StrategyRows.Add(new StrategyRow(info));
        }
        catch { /* liste vide si acces refuse */ }
    }

    [RelayCommand]
    private async Task CreateStrategyAsync()
    {
        try
        {
            await _tactics.CreateStrategyAsync(new StrategyCreateRequest(
                StrategyTitle, StrategyContent, StrategyMatchDate,
                StrategyLineup?.Id,
                SelectedStrategyVisibilityOption?.Value ?? StrategyVisibility.Staff,
                StrategyPublish));
            StrategyTitle = "";
            StrategyContent = "";
            StrategyMatchDate = null;
            StrategyPublish = false;
            await LoadStrategiesAsync();
            StatusMessage = "Stratégie enregistrée.";
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Stratégies", ex.Message);
        }
    }

    [RelayCommand]
    private async Task PublishStrategyAsync(StrategyRow? row)
    {
        if (row == null) return;
        try
        {
            await _tactics.PublishStrategyAsync(row.Info.Id);
            await LoadStrategiesAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Stratégies", ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteStrategyAsync(StrategyRow? row)
    {
        if (row == null) return;
        if (!_dialogs.Confirm("Supprimer cette stratégie ?")) return;
        try
        {
            await _tactics.DeleteStrategyAsync(row.Info.Id);
            await LoadStrategiesAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Stratégies", ex.Message);
        }
    }

    // ===== Seances =====

    private async Task LoadSessionsAsync()
    {
        SessionRows.Clear();
        try
        {
            var today = DateTime.Today;
            foreach (var info in await _tactics.GetSessionsAsync(today.AddDays(-7), today.AddDays(60)))
                SessionRows.Add(new TrainingSessionRow(info));
        }
        catch { /* liste vide si acces refuse */ }
    }

    [RelayCommand]
    private async Task CreateSessionAsync()
    {
        if (SessionDate == null)
        {
            _dialogs.ShowMessage("Séances", "Choisissez la date de la séance.");
            return;
        }

        try
        {
            await _tactics.CreateSessionAsync(new TrainingSessionCreateRequest(
                SessionDate.Value, SelectedSessionTypeOption?.Value ?? TrainingType.Tactical,
                SessionTitle, SessionDetails,
                SessionTargets.Where(t => t.IsChecked).Select(t => t.Position).ToList()));
            SessionTitle = "";
            SessionDetails = "";
            foreach (var target in SessionTargets) target.IsChecked = false;
            await LoadSessionsAsync();
            StatusMessage = "Séance enregistrée.";
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Séances", ex.Message);
        }
    }
}
