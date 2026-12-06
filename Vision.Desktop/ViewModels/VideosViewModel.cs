using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

// Carte video affichee dans les listes (menu Videos et fiche joueur)
public sealed record VideoCardRow(VideoListItem Item)
{
    public string Title => Item.Title;
    public string PlayerName => Item.PlayerName;
    public string? ThumbnailPath => Item.ThumbnailPath;
    public string DurationText => Mappers.FormatDuration(Item.DurationSec);
    public string DateText => Item.RecordedAt.ToString("dd/MM/yyyy");
    public string MarkerText => Item.MarkerCount == 1 ? "1 marqueur" : $"{Item.MarkerCount} marqueurs";
    public bool IsBestMoment => Item.IsBestMoment;
    public string SourceText => Item.Source == Domain.Enums.VideoSource.Cut ? "Extrait découpé" : "Import";
}

public partial class VideosViewModel : ViewModelBase
{
    private readonly IVideoService _videos;
    private readonly INavigationService _nav;
    private readonly IDialogService _dialogs;

    public ObservableCollection<VideoCardRow> Videos { get; } = [];

    [ObservableProperty] private VideoCardRow? _selectedVideo;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError), nameof(IsEmpty))] private string _errorMessage = "";
    [ObservableProperty] private string _statusMessage = "";

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool IsEmpty => Videos.Count == 0 && !IsBusy;

    public VideosViewModel(IVideoService videos, INavigationService nav, IDialogService dialogs)
    {
        _videos = videos;
        _nav = nav;
        _dialogs = dialogs;
        Title = "Vidéos";
    }

    public override Task InitializeAsync(object? parameter) => LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = "";
            var selectedId = SelectedVideo?.Item.Id;
            Videos.Clear();
            foreach (var item in await _videos.ListAllAsync())
                Videos.Add(new VideoCardRow(item));
            SelectedVideo = Videos.FirstOrDefault(v => v.Item.Id == selectedId) ?? Videos.FirstOrDefault();
            OnPropertyChanged(nameof(IsEmpty));
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void OpenVideo(VideoCardRow? row)
    {
        var target = row ?? SelectedVideo;
        if (target != null) _nav.NavigateTo<VideoPlayerViewModel>(target.Item.Id);
    }

    [RelayCommand]
    private async Task ImportVideoAsync()
    {
        if (await _dialogs.ShowDialogAsync<VideoImportDialogViewModel>())
            await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteVideoAsync()
    {
        if (SelectedVideo == null) return;
        if (!_dialogs.Confirm($"Supprimer définitivement la vidéo « {SelectedVideo.Title} » ?")) return;
        try
        {
            ErrorMessage = "";
            StatusMessage = "";
            await _videos.DeleteAsync(SelectedVideo.Item.Id);
            StatusMessage = "Vidéo supprimée.";
            await LoadAsync();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }
}
