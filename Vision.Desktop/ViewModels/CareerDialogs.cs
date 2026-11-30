using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class CareerEntryDialogViewModel : ViewModelBase
{
    private readonly ICareerService _career;
    private readonly IPlayerService _players;
    private Guid _playerId;

    public CareerEntryDialogViewModel(ICareerService career, IPlayerService players)
    {
        _career = career; _players = players;
        Title = "Nouvelle étape de carrière";
    }

    [ObservableProperty] private Option<Guid>? _clubOption;
    [ObservableProperty] private DateTime _startDate = DateTime.Today;
    [ObservableProperty] private DateTime? _endDate;
    [ObservableProperty] private CareerEntryType _type = CareerEntryType.Permanent;
    [ObservableProperty] private int _appearances;
    [ObservableProperty] private int _goals;
    [ObservableProperty] private decimal? _transferFee;
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Guid>> Clubs { get; } = new();
    public IReadOnlyList<Option<CareerEntryType>> Types { get; } = new List<Option<CareerEntryType>>
    {
        new("Formation", CareerEntryType.Youth), new("Transfert", CareerEntryType.Permanent),
        new("Prêt", CareerEntryType.Loan), new("Libre", CareerEntryType.FreeTransfer)
    };

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is Guid id) _playerId = id;
        var clubs = await _players.GetClubsAsync();
        Clubs.Clear();
        foreach (var c in clubs) Clubs.Add(new Option<Guid>(c.Name, c.Id));
        ClubOption = Clubs.FirstOrDefault();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (ClubOption == null) { ErrorText = "Choisissez un club."; return; }
        if (EndDate != null && EndDate.Value < StartDate) { ErrorText = "La date de fin précède la date de début."; return; }
        try
        {
            await _career.AddEntryAsync(new CareerEntry
            {
                PlayerId = _playerId, ClubId = ClubOption.Value, StartDate = StartDate.Date,
                EndDate = EndDate?.Date, Type = Type, Appearances = Appearances, Goals = Goals,
                TransferFee = TransferFee
            });
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}

public partial class ContractDialogViewModel : ViewModelBase
{
    private readonly ICareerService _career;
    private readonly IPlayerService _players;
    private Guid _playerId;

    public ContractDialogViewModel(ICareerService career, IPlayerService players)
    {
        _career = career; _players = players;
        Title = "Nouveau contrat";
    }

    [ObservableProperty] private Option<Guid>? _clubOption;
    [ObservableProperty] private DateTime _startDate = DateTime.Today;
    [ObservableProperty] private DateTime _endDate = DateTime.Today.AddYears(2);
    [ObservableProperty] private decimal? _annualSalary;
    [ObservableProperty] private decimal? _releaseClause;
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Guid>> Clubs { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is Guid id) _playerId = id;
        var clubs = await _players.GetClubsAsync();
        Clubs.Clear();
        foreach (var c in clubs) Clubs.Add(new Option<Guid>(c.Name, c.Id));
        ClubOption = Clubs.FirstOrDefault();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (ClubOption == null) { ErrorText = "Choisissez un club."; return; }
        if (EndDate < StartDate) { ErrorText = "La date de fin précède la date de début."; return; }
        try
        {
            await _career.AddContractAsync(new Contract
            {
                PlayerId = _playerId, ClubId = ClubOption.Value, StartDate = StartDate.Date,
                EndDate = EndDate.Date, AnnualSalary = AnnualSalary, ReleaseClause = ReleaseClause
            });
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}

public record GoalParameter(Guid PlayerId, Guid? GoalId = null);

public partial class GoalDialogViewModel : ViewModelBase
{
    private readonly ICareerService _career;
    private Guid _playerId;
    private Guid _goalId;

    public GoalDialogViewModel(ICareerService career)
    {
        _career = career;
        Title = "Nouvel objectif";
    }

    [ObservableProperty] private string _goalTitle = "";
    [ObservableProperty] private GoalCategory _category = GoalCategory.Sporting;
    [ObservableProperty] private DateTime _targetDate = DateTime.Today.AddMonths(6);
    [ObservableProperty] private int _progress;
    [ObservableProperty] private GoalStatus _status = GoalStatus.InProgress;
    [ObservableProperty] private string _errorText = "";

    public IReadOnlyList<Option<GoalCategory>> Categories { get; } = new List<Option<GoalCategory>>
    {
        new("Sportif", GoalCategory.Sporting), new("Physique", GoalCategory.Physical),
        new("Formation", GoalCategory.Education), new("Contrat", GoalCategory.Contract)
    };
    public IReadOnlyList<Option<GoalStatus>> Statuses { get; } = new List<Option<GoalStatus>>
    {
        new("En cours", GoalStatus.InProgress), new("Atteint", GoalStatus.Achieved),
        new("Abandonné", GoalStatus.Abandoned)
    };

    public override async Task InitializeAsync(object? parameter)
    {
        if (parameter is not GoalParameter p) return;
        _playerId = p.PlayerId;
        if (p.GoalId == null) return;
        var goal = (await _career.GetGoalsAsync(_playerId)).FirstOrDefault(g => g.Id == p.GoalId.Value);
        if (goal == null) return;
        _goalId = goal.Id;
        Title = "Mettre à jour l'objectif";
        GoalTitle = goal.Title;
        Category = goal.Category;
        TargetDate = goal.TargetDate;
        Progress = goal.Progress;
        Status = goal.Status;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(GoalTitle)) { ErrorText = "Le titre est obligatoire."; return; }
        try
        {
            await _career.SaveGoalAsync(new CareerGoal
            {
                Id = _goalId == Guid.Empty ? Guid.NewGuid() : _goalId,
                PlayerId = _playerId, Title = GoalTitle.Trim(), Category = Category,
                TargetDate = TargetDate.Date, Progress = Math.Clamp(Progress, 0, 100), Status = Status
            });
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}
