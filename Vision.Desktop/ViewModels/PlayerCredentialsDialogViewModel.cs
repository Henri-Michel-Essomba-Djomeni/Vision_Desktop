using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Models;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

public sealed record PlayerCredentialRow(string PlayerName, string Username, string Password);

// Affiche une seule fois les mots de passe temporaires generes
public partial class PlayerCredentialsDialogViewModel : ViewModelBase
{
    private readonly IFileDialogService _files;
    private readonly IDialogService _dialogs;

    public ObservableCollection<PlayerCredentialRow> Rows { get; } = [];

    [ObservableProperty] private string _statusMessage = "";

    public PlayerCredentialsDialogViewModel(IFileDialogService files, IDialogService dialogs)
    {
        _files = files;
        _dialogs = dialogs;
        Title = "Comptes joueurs créés";
    }

    public override Task InitializeAsync(object? parameter)
    {
        Rows.Clear();
        if (parameter is IEnumerable<PlayerAccountCredential> accounts)
        {
            foreach (var account in accounts)
                Rows.Add(new PlayerCredentialRow(account.PlayerName, account.Username, account.TemporaryPassword));
        }
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void Copy()
    {
        var text = string.Join(Environment.NewLine,
            Rows.Select(r => $"{r.PlayerName}\t{r.Username}\t{r.Password}"));
        try
        {
            System.Windows.Clipboard.SetText(text);
            StatusMessage = "Identifiants copiés dans le presse-papiers.";
        }
        catch (Exception ex)
        {
            StatusMessage = "Copie impossible : " + ex.Message;
        }
    }

    [RelayCommand]
    private void Export()
    {
        var path = _files.PickSaveFile(
            $"comptes-joueurs-{DateTime.Now:yyyyMMdd-HHmm}.csv",
            "Fichier CSV (*.csv)|*.csv");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            var builder = new StringBuilder();
            builder.AppendLine("Nom;Identifiant;Mot de passe temporaire");
            foreach (var row in Rows)
                builder.AppendLine($"{Escape(row.PlayerName)};{Escape(row.Username)};{Escape(row.Password)}");
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(true));

            _dialogs.ShowExportResult("Export des comptes", path);
            StatusMessage = "Fichier exporté.";
        }
        catch (Exception ex)
        {
            StatusMessage = "Export impossible : " + ex.Message;
        }
    }

    [RelayCommand]
    private void Close() => RequestClose(true);

    private static string Escape(string value) =>
        value.Replace(";", ",").Replace("\r", " ").Replace("\n", " ");
}
