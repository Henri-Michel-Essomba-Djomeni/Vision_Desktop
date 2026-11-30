using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class InjuryDialogViewModel : ViewModelBase
{
    private readonly IInjuryService _injuries;
    private Guid _playerId;

    public InjuryDialogViewModel(IInjuryService injuries)
    {
        _injuries = injuries;
        Title = "Ajouter une blessure";
    }

    [ObservableProperty] private string _type = "";
    [ObservableProperty] private string _bodyPart = "";
    [ObservableProperty] private InjurySeverity _severity = InjurySeverity.Minor;
    [ObservableProperty] private DateTime _startDate = DateTime.Today;
    [ObservableProperty] private DateTime _expectedReturn = DateTime.Today.AddDays(21);
    [ObservableProperty] private string _notes = "";
    [ObservableProperty] private string _errorText = "";

    public IReadOnlyList<Option<InjurySeverity>> Severities { get; } = new List<Option<InjurySeverity>>
    {
        new("Légère", InjurySeverity.Minor), new("Modérée", InjurySeverity.Moderate),
        new("Grave", InjurySeverity.Severe)
    };

    public override Task InitializeAsync(object? parameter)
    {
        if (parameter is Guid id) _playerId = id;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Type)) errors.Add("Le type de blessure est obligatoire.");
        if (string.IsNullOrWhiteSpace(BodyPart)) errors.Add("La zone du corps est obligatoire.");
        if (ExpectedReturn < StartDate) errors.Add("Le retour prévu précède la date de début.");
        if (errors.Count > 0) { ErrorText = string.Join("\n", errors); return; }
        try
        {
            await _injuries.AddAsync(new Injury
            {
                PlayerId = _playerId, Type = Type.Trim(), BodyPart = BodyPart.Trim(), Severity = Severity,
                StartDate = StartDate.Date, ExpectedReturn = ExpectedReturn.Date,
                Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim()
            });
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}
