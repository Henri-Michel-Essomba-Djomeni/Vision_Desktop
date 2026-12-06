using CommunityToolkit.Mvvm.Input;

namespace Vision.Desktop.ViewModels;

// Avis de confidentialite avant le premier envoi d'images a un service d'IA tiers
public partial class AiPrivacyDialogViewModel : ViewModelBase
{
    public AiPrivacyDialogViewModel() => Title = "Confidentialité";

    [RelayCommand]
    private void Accept() => RequestClose(true);

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
