using CommunityToolkit.Mvvm.ComponentModel;

namespace Vision.Desktop.ViewModels;

public abstract partial class ViewModelBase : ObservableValidator
{
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _title = "";

    // Utilise par les fenetres modales (DialogService)
    public event EventHandler<bool>? CloseRequested;
    protected void RequestClose(bool result) => CloseRequested?.Invoke(this, result);

    public virtual Task InitializeAsync(object? parameter) => Task.CompletedTask;
}
