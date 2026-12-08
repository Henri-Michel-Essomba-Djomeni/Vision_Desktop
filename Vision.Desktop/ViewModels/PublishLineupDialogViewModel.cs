using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Models;

namespace Vision.Desktop.ViewModels;

// Confirmation de publication : nombre de joueurs notifies et sans compte
public partial class PublishLineupDialogViewModel : ViewModelBase
{
    [ObservableProperty] private string _lineupName = "";
    [ObservableProperty] private int _assignedCount;
    [ObservableProperty] private int _withAccountCount;
    [ObservableProperty] private int _withoutAccountCount;

    public PublishLineupDialogViewModel() => Title = "Publier la composition";

    public override Task InitializeAsync(object? parameter)
    {
        if (parameter is LineupPublishPreview preview)
        {
            LineupName = preview.LineupName;
            AssignedCount = preview.AssignedCount;
            WithAccountCount = preview.WithAccountCount;
            WithoutAccountCount = preview.WithoutAccountCount;
        }
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void Confirm() => RequestClose(true);

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
