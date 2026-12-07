using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Vision.Desktop.ViewModels;

// Avis de confidentialite avant le premier envoi d'images a un service d'IA tiers
public partial class AiPrivacyDialogViewModel : ViewModelBase
{
    [ObservableProperty] private string _providerName = "Anthropic";

    public AiPrivacyDialogViewModel() => Title = "Confidentialité";

    // Le parametre nomme le fournisseur reellement utilise (Anthropic ou Google)
    public override Task InitializeAsync(object? parameter)
    {
        if (parameter is string name && !string.IsNullOrWhiteSpace(name))
            ProviderName = name;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void Accept() => RequestClose(true);

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
