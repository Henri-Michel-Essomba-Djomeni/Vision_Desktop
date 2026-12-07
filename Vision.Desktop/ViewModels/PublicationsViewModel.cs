using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Ligne de publication affichee dans l'historique (joueur, type, date, statut)
public sealed record PublicationRow(SocialPostInfo Info)
{
    public string PlayerName => Info.PlayerName;
    public string TypeText => Info.Platform switch
    {
        SocialPlatform.Showcase => "Vitrine HTML",
        SocialPlatform.YouTube => "YouTube",
        _ => "Pack de promotion"
    };
    public string StatusText => Info.Status switch
    {
        SocialPostStatus.Ready => "Prêt",
        SocialPostStatus.Published => "Publié",
        SocialPostStatus.Failed => "Échec",
        _ => "Brouillon"
    };
    public string DateText => Info.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
    public bool HasOutput => !string.IsNullOrWhiteSpace(Info.OutputPath);
    public bool HasExternalUrl => !string.IsNullOrWhiteSpace(Info.ExternalUrl);
}

public partial class PublicationsViewModel : ViewModelBase
{
    private readonly IPromotionService _promotion;
    private readonly IDialogService _dialogs;

    public ObservableCollection<PublicationRow> Publications { get; } = [];

    [ObservableProperty] private PublicationRow? _selectedPublication;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError), nameof(IsEmpty))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool IsEmpty => Publications.Count == 0 && !IsBusy;

    public PublicationsViewModel(IPromotionService promotion, IDialogService dialogs)
    {
        _promotion = promotion;
        _dialogs = dialogs;
        Title = "Publications";
    }

    public override Task InitializeAsync(object? parameter) => LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = "";
            var selectedId = SelectedPublication?.Info.Id;
            Publications.Clear();
            foreach (var info in await _promotion.ListAsync())
                Publications.Add(new PublicationRow(info));
            SelectedPublication = Publications.FirstOrDefault(p => p.Info.Id == selectedId)
                                  ?? Publications.FirstOrDefault();
            OnPropertyChanged(nameof(IsEmpty));
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        var path = SelectedPublication?.Info.OutputPath;
        if (string.IsNullOrWhiteSpace(path)) return;
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch (Exception ex) { ErrorMessage = "Ouverture du dossier impossible : " + ex.Message; }
    }

    [RelayCommand]
    private void OpenExternal()
    {
        var url = SelectedPublication?.Info.ExternalUrl;
        if (string.IsNullOrWhiteSpace(url)) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { ErrorMessage = "Ouverture impossible : " + ex.Message; }
    }

    [RelayCommand]
    private async Task DeletePublicationAsync()
    {
        if (SelectedPublication == null) return;
        if (!_dialogs.Confirm("Supprimer cette publication et ses fichiers générés ?")) return;
        try
        {
            ErrorMessage = "";
            StatusMessage = "";
            await _promotion.DeleteAsync(SelectedPublication.Info.Id);
            StatusMessage = "Publication supprimée.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }
}
