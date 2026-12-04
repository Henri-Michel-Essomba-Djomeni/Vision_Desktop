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
        return window.ShowDialog() == true;
    }

    public void ShowMessage(string title, string message)
    {
        ShowDarkDialog(title, message, false);
    }

    public bool Confirm(string message)
    {
        return ShowDarkDialog("Confirmation", message, true);
    }

    // Dialogue sombre simple (pas de MessageBox systeme)
    private static bool ShowDarkDialog(string title, string message, bool confirm)
    {
        var bg = Brush("#1C1F26");
        var surface = Brush("#252A33");
        var text = Brush("#E5E7EB");
        var muted = Brush("#9CA3AF");
        var primary = Brush("#2D7FF9");

        var window = new Window
        {
            Title = title,
            Owner = System.Windows.Application.Current.MainWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = bg,
            Foreground = text,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            ShowInTaskbar = false
        };

        var root = new StackPanel { Margin = new Thickness(24), MinWidth = 420 };
        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = text,
            Margin = new Thickness(0, 0, 0, 12)
        });
        root.Children.Add(new TextBlock
        {
            Text = message,
            Foreground = muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 20)
        });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        bool result = false;

        if (confirm)
        {
            var cancel = MakeButton("Annuler", surface, text, false);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += (_, _) => { result = false; window.DialogResult = false; };
            buttons.Children.Add(cancel);
        }

        var ok = MakeButton(confirm ? "Confirmer" : "OK", primary, Brushes.White, true);
        ok.Click += (_, _) => { result = true; window.DialogResult = true; };
        buttons.Children.Add(ok);

        root.Children.Add(buttons);
        window.Content = root;
        window.ShowDialog();
        return result;
    }

    private static Button MakeButton(string content, Brush background, Brush foreground, bool primary)
    {
        return new Button
        {
            Content = content,
            Padding = new Thickness(16, 8, 16, 8),
            MinWidth = 96,
            Background = background,
            Foreground = foreground,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
            FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal
        };
    }

    private static SolidColorBrush Brush(string hex) =>
        (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
