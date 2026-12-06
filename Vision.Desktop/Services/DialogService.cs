using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Vision.Desktop.ViewModels;
using Vision.Desktop.Views;

namespace Vision.Desktop.Services;

public interface IDialogService
{
    Task<bool> ShowDialogAsync<TViewModel>(object? parameter = null) where TViewModel : ViewModelBase;
    void ShowMessage(string title, string message);
    bool Confirm(string message);
    void ShowExportResult(string title, string path);
    void ShowCrash(string message, string? logPath);
}

public class DialogService : IDialogService
{
    private readonly IServiceProvider _provider;
    public DialogService(IServiceProvider provider) => _provider = provider;

    public async Task<bool> ShowDialogAsync<TViewModel>(object? parameter = null) where TViewModel : ViewModelBase
    {
        var vm = _provider.GetRequiredService<TViewModel>();
        await vm.InitializeAsync(parameter);
        var window = new DialogWindow { DataContext = vm, Owner = System.Windows.Application.Current.MainWindow };
        vm.CloseRequested += (_, result) => window.DialogResult = result;
        try
        {
            return window.ShowDialog() == true;
        }
        finally
        {
            // Les dialogues qui interrogent un service en arriere-plan (Telegram) liberent leurs ressources
            (vm as IDisposable)?.Dispose();
        }
    }

    public void ShowMessage(string title, string message)
    {
        ShowDarkDialog(title, message, "OK", null, null);
    }

    // Dialogue de plantage avec acces direct au journal
    public void ShowCrash(string message, string? logPath) =>
        ShowCrashDialog("Erreur inattendue", message, logPath);

    public static void ShowCrashDialog(string title, string message, string? logPath)
    {
        var choice = ShowDarkDialog(title, message, "Ouvrir le journal", "Fermer", null);
        if (choice != DialogChoice.Primary || string.IsNullOrWhiteSpace(logPath) || !File.Exists(logPath)) return;

        try { Process.Start(new ProcessStartInfo(logPath) { UseShellExecute = true }); }
        catch
        {
            // L'ouverture du journal ne doit pas bloquer l'application
        }
    }

    public bool Confirm(string message)
    {
        return ShowDarkDialog("Confirmation", message, "Confirmer", "Annuler", null) == DialogChoice.Primary;
    }

    public void ShowExportResult(string title, string path)
    {
        var choice = ShowDarkDialog(title, $"Le fichier a été enregistré :\n{path}", "Ouvrir le fichier", "Fermer", "Ouvrir le dossier");
        try
        {
            if (choice == DialogChoice.Primary && File.Exists(path))
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            else if (choice == DialogChoice.Tertiary)
            {
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                    Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            }
        }
        catch
        {
            // L'ouverture du fichier ne doit pas bloquer l'application
        }
    }

    private enum DialogChoice { Primary, Secondary, Tertiary }

    // Dialogue sombre unique (aucun MessageBox systeme)
    private static DialogChoice ShowDarkDialog(string title, string message, string primaryLabel, string? secondaryLabel, string? tertiaryLabel)
    {
        var bg = ThemeBrush("Brush.Surface", "#0E1A2E");
        var surface = ThemeBrush("Brush.Surface2", "#13223A");
        var border = ThemeBrush("Brush.Border", "#1F2F4A");
        var text = ThemeBrush("Brush.Text", "#E8EEF8");
        var muted = ThemeBrush("Brush.TextMuted", "#8A9AB8");
        var primary = ThemeBrush("Brush.Primary", "#22C55E");
        var onPrimary = ThemeBrush("Brush.OnPrimary", "#06210F");
        var owner = System.Windows.Application.Current?.MainWindow;

        var window = new Window
        {
            Title = title,
            Owner = owner,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = bg,
            Foreground = text,
            FontFamily = ThemeFont(),
            FontSize = 14,
            ShowInTaskbar = false
        };
        WindowThemeService.Apply(window);

        var root = new StackPanel { Margin = new Thickness(28), MinWidth = 440, MaxWidth = 640 };
        string glyph = title.Contains("Erreur", StringComparison.OrdinalIgnoreCase)
                       || message.Contains("impossible", StringComparison.OrdinalIgnoreCase) ? "⚠"
                       : title.Contains("Confirmation", StringComparison.OrdinalIgnoreCase) ? "?"
                       : title.Contains("Export", StringComparison.OrdinalIgnoreCase) ? "✔" : "ℹ";
        var icon = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = surface,
            BorderBrush = border, BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12)
        };
        icon.Child = new TextBlock
        {
            Text = glyph, FontSize = 21, FontFamily = new FontFamily("Segoe UI Symbol"),
            Foreground = glyph == "⚠" ? ThemeBrush("Brush.Warning", "#F59E0B") : text,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        root.Children.Add(icon);
        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = text,
            Margin = new Thickness(0, 0, 0, 12)
        });
        root.Children.Add(new TextBlock
        {
            Text = message,
            Foreground = muted,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 22,
            Margin = new Thickness(0, 0, 0, 22)
        });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DialogChoice result = DialogChoice.Secondary;

        if (!string.IsNullOrWhiteSpace(tertiaryLabel))
        {
            var tertiary = MakeButton(tertiaryLabel, Brushes.Transparent, text, border, false);
            tertiary.Margin = new Thickness(0, 0, 10, 0);
            tertiary.Click += (_, _) => { result = DialogChoice.Tertiary; window.DialogResult = true; };
            buttons.Children.Add(tertiary);
        }
        if (!string.IsNullOrWhiteSpace(secondaryLabel))
        {
            var cancel = MakeButton(secondaryLabel, Brushes.Transparent, text, border, false);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += (_, _) => { result = DialogChoice.Secondary; window.DialogResult = false; };
            buttons.Children.Add(cancel);
        }
        var ok = MakeButton(primaryLabel, primary, onPrimary, primary, true);
        ok.Click += (_, _) => { result = DialogChoice.Primary; window.DialogResult = true; };
        buttons.Children.Add(ok);

        root.Children.Add(buttons);
        window.Content = root;
        window.ShowDialog();
        return result;
    }

    private static Button MakeButton(string content, Brush background, Brush foreground, Brush border, bool primary)
    {
        return new Button
        {
            Content = content,
            Padding = new Thickness(16, 9, 16, 9),
            MinWidth = 110,
            Background = background,
            Foreground = foreground,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand,
            FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal
        };
    }

    private static SolidColorBrush ThemeBrush(string key, string fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as SolidColorBrush
        ?? (SolidColorBrush)new BrushConverter().ConvertFromString(fallback)!;

    private static FontFamily ThemeFont() =>
        System.Windows.Application.Current?.TryFindResource("Font.Main") as FontFamily
        ?? new FontFamily("Segoe UI");
}
