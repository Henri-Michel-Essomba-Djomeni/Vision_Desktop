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
    private readonly IDialogService _dialogs;
    public NavigationService(IServiceProvider provider, IDialogService dialogs)
    {
        _provider = provider;
        _dialogs = dialogs;
    }

    public ViewModelBase? Current { get; private set; }
    public event EventHandler? CurrentChanged;

    public void NavigateTo<TViewModel>(object? parameter = null) where TViewModel : ViewModelBase
    {
        var vm = _provider.GetRequiredService<TViewModel>();
        Current = vm;
        CurrentChanged?.Invoke(this, EventArgs.Empty);
        _ = InitializeAsync(vm, parameter);
    }

    private async Task InitializeAsync(ViewModelBase vm, object? parameter)
    {
        vm.IsBusy = true;
        try { await vm.InitializeAsync(parameter); }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Erreur de chargement", "Impossible de charger cet écran :\n" + ex.Message);
        }
        finally { vm.IsBusy = false; }
    }
}
