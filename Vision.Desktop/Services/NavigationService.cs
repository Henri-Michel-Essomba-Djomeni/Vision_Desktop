using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Services;

public interface INavigationService
{
    ViewModelBase? Current { get; }
    event EventHandler? CurrentChanged;
    void NavigateTo<TViewModel>(object? parameter = null) where TViewModel : ViewModelBase;
}

public class NavigationService : INavigationService
{
    private readonly IServiceProvider _provider;
    public NavigationService(IServiceProvider provider) => _provider = provider;

    public ViewModelBase? Current { get; private set; }
    public event EventHandler? CurrentChanged;

    public void NavigateTo<TViewModel>(object? parameter = null) where TViewModel : ViewModelBase
    {
        var vm = _provider.GetRequiredService<TViewModel>();
        Current = vm;
        CurrentChanged?.Invoke(this, EventArgs.Empty);
        _ = InitializeAsync(vm, parameter);
    }

    private static async Task InitializeAsync(ViewModelBase vm, object? parameter)
    {
        vm.IsBusy = true;
        try { await vm.InitializeAsync(parameter); }
        catch (Exception ex)
        {
            MessageBox.Show("Impossible de charger cet écran :\n" + ex.Message, "Vision", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { vm.IsBusy = false; }
    }
}
