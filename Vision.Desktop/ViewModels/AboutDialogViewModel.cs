using CommunityToolkit.Mvvm.Input;

namespace Vision.Desktop.ViewModels;

public partial class AboutDialogViewModel : ViewModelBase
{
    public AboutDialogViewModel()
    {
        Title = "À propos de Vision";
        var v = typeof(AboutDialogViewModel).Assembly.GetName().Version;
        VersionText = v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    public string VersionText { get; }

    [RelayCommand] private void Close() => RequestClose(true);
}
