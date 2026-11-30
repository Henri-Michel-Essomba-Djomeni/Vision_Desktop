namespace Vision.Desktop.ViewModels;

// Ecran vide temporaire : remplace au fil des phases
public class PlaceholderViewModel : ViewModelBase
{
    public override Task InitializeAsync(object? parameter)
    {
        Title = parameter as string ?? "Écran";
        return Task.CompletedTask;
    }
}
