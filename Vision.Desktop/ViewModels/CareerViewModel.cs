using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public record CareerRow(Guid Id, string ClubName, string Period, string TypeText, string Detail);
public record ContractRow(Guid Id, string ClubName, string Period, string StatusText, BadgeKind StatusKind, string SalaryText);
public record GoalRow(Guid Id, string Title, string CategoryText, string TargetText, int Progress,
    string StatusText, BadgeKind StatusKind);
public record ExpiringRow(string PlayerName, string ClubName, string EndText);

public partial class CareerViewModel : ViewModelBase
{
    private readonly ICareerService _career;
    private readonly IPlayerService _players;
    private readonly IDialogService _dialogs;
    private bool _suppressAutoLoad = true;
    private static readonly System.Globalization.CultureInfo Fr = Labels.Culture;

    public CareerViewModel(ICareerService career, IPlayerService players, IDialogService dialogs)
    {
        _career = career; _players = players; _dialogs = dialogs;
        Title = "Carrière";
    }

    [ObservableProperty] private Option<Guid>? _selectedPlayerOption;
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Guid>> Players { get; } = new();
    public ObservableCollection<CareerRow> Entries { get; } = new();
    public ObservableCollection<ContractRow> Contracts { get; } = new();
    public ObservableCollection<GoalRow> Goals { get; } = new();
    public ObservableCollection<ExpiringRow> Expiring { get; } = new();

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
            Entries.Clear();
            foreach (var e in await _career.GetEntriesAsync(id.Value))
                Entries.Add(new CareerRow(e.Id, e.Club?.Name ?? "Club", Period(e.StartDate, e.EndDate),
                    EntryTypeText(e.Type), $"{e.Appearances} apparitions · {e.Goals} buts"));

            Contracts.Clear();
            foreach (var c in await _career.GetContractsAsync(id.Value))
            {
                var status = StatusRules.ContractStatusOf(c.EndDate, DateTime.Today);
                Contracts.Add(new ContractRow(c.Id, c.Club?.Name ?? "Club",
                    $"{c.StartDate:dd/MM/yyyy} – {c.EndDate:dd/MM/yyyy}", StatusText(status), StatusKind(status),
                    c.AnnualSalary == null ? "—" : c.AnnualSalary.Value.ToString("N0", Fr) + " €/an"));
            }

            Goals.Clear();
            foreach (var g in await _career.GetGoalsAsync(id.Value))
                Goals.Add(new GoalRow(g.Id, g.Title, CategoryText(g.Category), g.TargetDate.ToString("dd/MM/yyyy", Fr),
                    g.Progress, StatusText(g.Status), StatusKind(g.Status)));
            CountText = $"{Entries.Count} étape(s) · {Contracts.Count} contrat(s) · {Goals.Count} objectif(s)";
            ErrorText = "";

            Expiring.Clear();
            foreach (var c in await _career.GetExpiringContractsAsync(180))
                Expiring.Add(new ExpiringRow(c.Player?.FullName ?? "Joueur", c.Club?.Name ?? "Club",
                    c.EndDate.ToString("dd/MM/yyyy", Fr)));
        }
        catch (Exception ex) { ErrorText = "Chargement impossible : " + ex.Message; }
    }

    [RelayCommand]
    private async Task AddEntryAsync()
    {
        if (SelectedPlayerOption != null && await _dialogs.ShowDialogAsync<CareerEntryDialogViewModel>(SelectedPlayerOption.Value))
            await LoadAsync();
    }

    [RelayCommand]
    private async Task AddContractAsync()
    {
        if (SelectedPlayerOption != null && await _dialogs.ShowDialogAsync<ContractDialogViewModel>(SelectedPlayerOption.Value))
            await LoadAsync();
    }

    [RelayCommand]
    private async Task AddGoalAsync()
    {
        if (SelectedPlayerOption == null) return;
        if (await _dialogs.ShowDialogAsync<GoalDialogViewModel>(new GoalParameter(SelectedPlayerOption.Value)))
            await LoadAsync();
    }

    [RelayCommand]
    private async Task UpdateGoalAsync(Guid goalId)
    {
        if (SelectedPlayerOption == null) return;
        if (await _dialogs.ShowDialogAsync<GoalDialogViewModel>(new GoalParameter(SelectedPlayerOption.Value, goalId)))
            await LoadAsync();
    }

    private static string Period(DateTime start, DateTime? end) =>
        $"{start:MM/yyyy} – {(end == null ? "aujourd'hui" : end.Value.ToString("MM/yyyy"))}";
    private static string EntryTypeText(CareerEntryType t) => t switch
    {
        CareerEntryType.Youth => "Formation", CareerEntryType.Permanent => "Transfert",
        CareerEntryType.Loan => "Prêt", _ => "Libre"
    };
    private static string CategoryText(GoalCategory c) => c switch
    {
        GoalCategory.Sporting => "Sportif", GoalCategory.Physical => "Physique",
        GoalCategory.Education => "Formation", _ => "Contrat"
    };
    private static string StatusText(ContractStatus s) => s switch
    {
        ContractStatus.Expired => "Expiré", ContractStatus.ExpiringSoon => "Expire bientôt", _ => "En cours"
    };
    private static BadgeKind StatusKind(ContractStatus s) => s switch
    {
        ContractStatus.Expired => BadgeKind.Danger, ContractStatus.ExpiringSoon => BadgeKind.Warning,
        _ => BadgeKind.Success
    };
    private static string StatusText(GoalStatus s) => s switch
    {
        GoalStatus.Achieved => "Atteint", GoalStatus.Abandoned => "Abandonné", _ => "En cours"
    };
    private static BadgeKind StatusKind(GoalStatus s) => s switch
    {
        GoalStatus.Achieved => BadgeKind.Success, GoalStatus.Abandoned => BadgeKind.Danger,
        _ => BadgeKind.Info
    };
}
