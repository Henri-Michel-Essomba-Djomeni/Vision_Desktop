using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

// A propos de Vision : version, auteur, technologies, licences tierces,
// dossiers de donnees et de journaux, cadrage honnete sur l'IA
public partial class AboutDialogViewModel : ViewModelBase
{
    public AboutDialogViewModel()
    {
        Title = "À propos de Vision";
        var v = typeof(AboutDialogViewModel).Assembly.GetName().Version;
        VersionText = v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        DataDirectoryText = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vision");
        LogsDirectoryText = CrashLogService.LogDirectory;
    }

    public string VersionText { get; }
    public string DataDirectoryText { get; }
    public string LogsDirectoryText { get; }

    [RelayCommand]
    private void OpenDataFolder() => OpenFolder(DataDirectoryText);

    [RelayCommand]
    private void OpenLogsFolder() => OpenFolder(LogsDirectoryText);

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch { /* l'ouverture du dossier ne doit jamais planter l'application */ }
    }

    [RelayCommand] private void Close() => RequestClose(true);
}
