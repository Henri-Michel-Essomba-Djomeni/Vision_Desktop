using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

// Ligne d'aperçu d'un fichier d'import : valide, doublon ou rejetee avec raison
public sealed record ImportRowView(int Line, string Name, string StatusText, string Reason, Brush StatusBrush)
{
    public static ImportRowView From(Application.Models.PlayerImportRowPreview row) => new(
        row.LineNumber,
        row.DisplayName,
        row.IsDuplicate ? "Doublon ignoré" : row.IsValid ? "Valide" : "Rejeté",
        row.Reason,
        Res(row.IsDuplicate ? "Brush.Warning" : row.IsValid ? "Brush.Success" : "Brush.Danger",
            row.IsDuplicate ? Brushes.Orange : row.IsValid ? Brushes.SeaGreen : Brushes.IndianRed));

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;
}

// Dialogue d'import CSV de joueurs : choix du fichier, apercu ligne par
// ligne, modele telechargeable, import des lignes valides uniquement
public partial class ImportPlayersDialogViewModel : ViewModelBase
{
    private readonly IPlayerCsvImportService _import;
    private readonly IDialogService _dialogs;
    private readonly IFileDialogService _files;

    [ObservableProperty] private string _filePath = "";
    [ObservableProperty] private string _summaryText = "Choisissez un fichier CSV pour afficher l'aperçu.";
    [ObservableProperty] private bool _busy;

    public ObservableCollection<ImportRowView> Rows { get; } = new();

    public ImportPlayersDialogViewModel(IPlayerCsvImportService import, IDialogService dialogs,
        IFileDialogService files)
    {
        _import = import;
        _dialogs = dialogs;
        _files = files;
        Title = "Importer des joueurs";
    }

    [RelayCommand]
    private async Task PickFileAsync()
    {
        var path = _files.PickOpenFile("Fichiers CSV (*.csv)|*.csv");
        if (string.IsNullOrWhiteSpace(path)) return;
        FilePath = path;
        await RefreshPreviewAsync();
    }

    [RelayCommand]
    private void DownloadTemplate()
    {
        var path = _files.PickSaveFile("modele-joueurs.csv", "Fichiers CSV (*.csv)|*.csv");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            File.WriteAllText(path, _import.BuildTemplateCsv(), new UTF8Encoding(true));
            _dialogs.ShowExportResult("Modèle téléchargé", path);
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Modèle CSV", "Téléchargement impossible : " + ex.Message);
        }
    }

    private async Task RefreshPreviewAsync()
    {
        Busy = true;
        try
        {
            var preview = await _import.PreviewAsync(FilePath);
            Rows.Clear();
            foreach (var row in preview.Rows)
                Rows.Add(ImportRowView.From(row));
            SummaryText =
                $"{preview.ValidCount} valides · {preview.DuplicateCount} doublons ignorés · {preview.InvalidCount} invalides";
        }
        catch (Exception ex)
        {
            SummaryText = "Aperçu impossible : " + ex.Message;
        }
        finally { Busy = false; }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (string.IsNullOrWhiteSpace(FilePath)) return;
        Busy = true;
        try
        {
            var summary = await _import.ImportAsync(FilePath);
            SummaryText =
                $"Import terminé : {summary.ImportedCount} joueurs ajoutés "
                + $"({summary.DuplicateCount} doublons ignorés, {summary.InvalidCount} invalides).";
            RequestClose(true);
        }
        catch (Exception ex)
        {
            _dialogs.ShowMessage("Import CSV", ex.Message);
        }
        finally { Busy = false; }
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
