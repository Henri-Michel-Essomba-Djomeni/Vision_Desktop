using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Desktop.Services;

namespace Vision.Desktop.ViewModels;

// Dialogue d'import video : joueur, fichier, titre, date et consentement
// obligatoire (note obligatoire pour les mineurs,	validee aussi cote service).
public partial class VideoImportDialogViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly IVideoService _videos;
    private readonly IFileDialogService _files;

    public ObservableCollection<PlayerListItem> PlayerOptions { get; } = [];

    [ObservableProperty] private Guid? _selectedPlayerId;
    [ObservableProperty] private string _sourcePath = "";
    [ObservableProperty] private string _clipTitle = "";
    [ObservableProperty] private DateTime? _recordedAt = DateTime.Today;
    [ObservableProperty] private bool _consentConfirmed;
    [ObservableProperty] private string _consentNote = "";
    [ObservableProperty] private bool _isMinorSelected;
    [ObservableProperty] private double _importProgress;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = "";
    [ObservableProperty] private string _importHintText = "";
    [ObservableProperty] private bool _hasImportHint = true;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool ConsentNoteRequired => IsMinorSelected;

    public VideoImportDialogViewModel(IPlayerService players, IVideoService videos, IFileDialogService files)
    {
        _players = players;
        _videos = videos;
        _files = files;
        Title = "Importer une vidéo";
    }

    public override async Task InitializeAsync(object? parameter)
    {
        try
        {
            PlayerOptions.Clear();
            foreach (var player in await _players.GetListAsync(new PlayerFilter()))
                PlayerOptions.Add(player);

            if (parameter is Guid playerId && PlayerOptions.Any(p => p.Id == playerId))
                SelectedPlayerId = playerId;
            else
                SelectedPlayerId = PlayerOptions.FirstOrDefault()?.Id;
            RefreshMinor();
            RefreshImportHint();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
    }

    partial void OnSelectedPlayerIdChanged(Guid? value)
    {
        RefreshMinor();
        ImportCommand.NotifyCanExecuteChanged();
        RefreshImportHint();
    }

    partial void OnSourcePathChanged(string value)
    {
        ImportCommand.NotifyCanExecuteChanged();
        RefreshImportHint();
    }

    partial void OnClipTitleChanged(string value)
    {
        ImportCommand.NotifyCanExecuteChanged();
        RefreshImportHint();
    }

    partial void OnConsentConfirmedChanged(bool value)
    {
        ImportCommand.NotifyCanExecuteChanged();
        RefreshImportHint();
    }

    private void RefreshMinor()
    {
        var player = PlayerOptions.FirstOrDefault(p => p.Id == SelectedPlayerId);
        IsMinorSelected = player != null && player.Age < 18;
        OnPropertyChanged(nameof(ConsentNoteRequired));
    }

    private bool CanImport() =>
        SelectedPlayerId.HasValue && !string.IsNullOrWhiteSpace(SourcePath) &&
        !string.IsNullOrWhiteSpace(ClipTitle) && ConsentConfirmed && !IsBusy;

    // Texte d'aide expliquant pourquoi le bouton Importer est encore grise
    private void RefreshImportHint()
    {
        var missing = new List<string>();
        if (!SelectedPlayerId.HasValue) missing.Add("choisissez un joueur");
        if (string.IsNullOrWhiteSpace(SourcePath)) missing.Add("choisissez un fichier vidéo");
        if (string.IsNullOrWhiteSpace(ClipTitle)) missing.Add("saisissez un titre");
        if (!ConsentConfirmed) missing.Add("confirmez le consentement");

        HasImportHint = missing.Count > 0 && !IsBusy;
        ImportHintText = missing.Count == 0
            ? ""
            : "Pour importer : " + string.Join(", ", missing) + ".";
    }

    [RelayCommand]
    private void PickFile()
    {
        var path = _files.PickOpenFile(
            "Vidéos (*.mp4;*.mov;*.avi;*.mkv)|*.mp4;*.mov;*.avi;*.mkv|Tous les fichiers (*.*)|*.*");
        if (string.IsNullOrWhiteSpace(path)) return;
        SourcePath = path;
        if (string.IsNullOrWhiteSpace(ClipTitle))
            ClipTitle = Path.GetFileNameWithoutExtension(path);
    }

    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task ImportAsync()
    {
        ErrorMessage = "";
        try
        {
            IsBusy = true;
            ImportProgress = 0;
            var progress = new Progress<double>(value => ImportProgress = value);
            await _videos.ImportAsync(new ImportVideoRequest(
                SelectedPlayerId!.Value,
                SourcePath,
                ClipTitle,
                RecordedAt ?? DateTime.Today,
                ConsentConfirmed,
                ConsentNote), progress);
            RequestClose(true);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
            RefreshImportHint();
            ImportCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
