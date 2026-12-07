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

    // Meme principe pour les cles API IA : jamais affichees apres la saisie
    private async void OnSaveAnthropicKeyClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        var key = AnthropicKeyPasswordBox.Password;
        await vm.SaveAnthropicKeyAsync(key);
        AnthropicKeyPasswordBox.Clear();
    }

    private async void OnSaveGeminiKeyClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        var key = GeminiKeyPasswordBox.Password;
        await vm.SaveGeminiKeyAsync(key);
        GeminiKeyPasswordBox.Clear();
    }

    // Identifiants YouTube : transmis au ViewModel puis effaces des champs
    private async void OnSaveYouTubeClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        var clientId = YouTubeClientIdBox.Password;
        var clientSecret = YouTubeClientSecretBox.Password;
        await vm.SaveYouTubeCredentialsAsync(clientId, clientSecret);
        YouTubeClientIdBox.Clear();
        YouTubeClientSecretBox.Clear();
    }
}
