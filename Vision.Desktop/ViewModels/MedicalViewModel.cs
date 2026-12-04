using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public record InjuryRow(Guid Id, Guid PlayerId, string PlayerName, string Type, string BodyPart,
    string SeverityText, BadgeKind SeverityKind, string DateText, string StatusText, BadgeKind StatusKind);
public record RiskRow(Guid PlayerId, string PlayerName, double Risk, string RiskText, BadgeKind RiskKind, Brush RiskBrush);

public partial class MedicalViewModel : ViewModelBase
{
    private readonly IInjuryService _injuries;
    private readonly IPlayerService _players;
    private readonly IDialogService _dialogs;
    private readonly INavigationService _nav;
    private bool _suppressAutoLoad = true;

    public MedicalViewModel(IInjuryService injuries, IPlayerService players, IDialogService dialogs,
        INavigationService nav)
    {
        _injuries = injuries; _players = players; _dialogs = dialogs; _nav = nav;
        Title = "Médical";
    }

    [ObservableProperty] private Option<Guid>? _selectedPlayerOption;
    [ObservableProperty] private bool _hasActiveInjuries;
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Guid>> Players { get; } = new();
    public ObservableCollection<InjuryRow> Active { get; } = new();
    public ObservableCollection<InjuryRow> History { get; } = new();
    public ObservableCollection<RiskRow> Risks { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        var list = await _players.GetListAsync(new PlayerFilter());
        Players.Clear();
        foreach (var p in list) Players.Add(new Option<Guid>(p.FullName, p.Id));
        SelectedPlayerOption = parameter is Guid id
            ? Players.FirstOrDefault(o => o.Value == id) ?? Players.FirstOrDefault()
            : Players.FirstOrDefault();
        _suppressAutoLoad = false;
        await LoadAsync();
    }

    partial void OnSelectedPlayerOptionChanged(Option<Guid>? value)
    {
        if (_suppressAutoLoad) return;
        _ = LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var id = SelectedPlayerOption?.Value;
        if (id == null) return;
        try
        {
            Active.Clear();
            foreach (var i in await _injuries.GetActiveAsync(id.Value)) Active.Add(ToRow(i, true));
            HasActiveInjuries = Active.Count > 0;
            History.Clear();
            foreach (var i in await _injuries.GetHistoryAsync(id.Value)) History.Add(ToRow(i, false));
            CountText = $"{Active.Count} blessure(s) active(s) · {History.Count} dans l'historique";

            var riskRows = new List<RiskRow>();
            foreach (var p in await _players.GetListAsync(new PlayerFilter()))
            {
                var profile = await _players.GetProfileAsync(p.Id);
                if (profile == null) continue;
                var level = profile.Score.RiskLevel;
                riskRows.Add(new RiskRow(p.Id, p.FullName, profile.Score.InjuryRisk,
                    Mappers.RiskShortText(level), Mappers.RiskKind(level), Mappers.BrushFor(Mappers.RiskKind(level))));
            }
            Risks.Clear();
            foreach (var row in riskRows.OrderByDescending(r => r.Risk).ThenBy(r => r.PlayerName))
                Risks.Add(row);
            ErrorText = "";
        }
        catch (Exception ex) { ErrorText = "Chargement impossible : " + ex.Message; }
    }

    [RelayCommand]
    private async Task AddInjuryAsync()
    {
        if (SelectedPlayerOption != null && await _dialogs.ShowDialogAsync<InjuryDialogViewModel>(SelectedPlayerOption.Value))
            await LoadAsync();
    }

    [RelayCommand]
    private async Task MarkReturnedAsync(Guid injuryId)
    {
        if (!_dialogs.Confirm("Marquer cette blessure comme rétablie aujourd'hui ?")) return;
        await _injuries.MarkReturnedAsync(injuryId, DateTime.Today);
        await LoadAsync();
    }

    [RelayCommand] private void OpenPlayer(Guid playerId) => _nav.NavigateTo<PlayerProfileViewModel>(playerId);

    private static InjuryRow ToRow(Injury i, bool active) => new(
        i.Id, i.PlayerId, i.Player?.FullName ?? "Joueur", i.Type, i.BodyPart,
        StatusRules.SeverityText(i.Severity), Mappers.SeverityKind(i.Severity),
        $"{i.StartDate:dd/MM/yyyy} · retour prévu {i.ExpectedReturn:dd/MM/yyyy}",
        active ? "Active" : i.ActualReturn == null ? "En cours" : $"Rétabli le {i.ActualReturn:dd/MM/yyyy}",
        active ? BadgeKind.Warning : BadgeKind.Success);
}
