using System.Windows;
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

    public void ShowMessage(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public bool Confirm(string message) =>
        MessageBox.Show(message, "Vision", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}
