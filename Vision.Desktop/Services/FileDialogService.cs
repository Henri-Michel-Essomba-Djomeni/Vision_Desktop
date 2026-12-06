using Microsoft.Win32;
namespace Vision.Desktop.Services;

public interface IFileDialogService
{
    string? PickSaveFile(string defaultName, string filter);
    string? PickOpenFile(string filter);
}

public class FileDialogService : IFileDialogService
{
    public string? PickSaveFile(string defaultName, string filter)
    {
        var dialog = new SaveFileDialog
        {
            FileName = defaultName,
            Filter = filter,
            AddExtension = true,
            OverwritePrompt = true
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? PickOpenFile(string filter)
    {
        var dialog = new OpenFileDialog
        {
            Filter = filter,
            CheckFileExists = true,
            Multiselect = false
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
