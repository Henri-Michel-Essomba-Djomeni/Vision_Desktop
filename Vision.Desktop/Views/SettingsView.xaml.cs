using System.Windows;
using System.Windows.Controls;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    // Le PasswordBox n'est pas liable : on transmet le jeton saisi puis on efface le champ
    private async void OnSaveTokenClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        var token = TokenPasswordBox.Password;
        await vm.SaveTelegramTokenAsync(token);
        TokenPasswordBox.Clear();
    }

    // Meme principe pour la cle API IA : jamais affichee apres la saisie
    private async void OnSaveAiKeyClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        var key = AiKeyPasswordBox.Password;
        await vm.SaveAiKeyAsync(key);
        AiKeyPasswordBox.Clear();
    }
}
