using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Desktop.Services;
using Vision.Domain.Entities;

namespace Vision.Desktop.ViewModels;

public record ShortlistItemRow(Guid PlayerId, string PlayerName, string Reason, string AddedText);

public partial class ShortlistsViewModel : ViewModelBase
{
    private readonly IShortlistService _shortlists;
    private readonly IDialogService _dialogs;
    private readonly INavigationService _nav;
    private bool _suppressAutoLoad = true;

    public ShortlistsViewModel(IShortlistService shortlists, IDialogService dialogs, INavigationService nav)
    {
        _shortlists = shortlists; _dialogs = dialogs; _nav = nav;
        Title = "Shortlists";
    }

    [ObservableProperty] private Shortlist? _selectedList;
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Shortlist> Lists { get; } = new();
    public ObservableCollection<ShortlistItemRow> Items { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        await LoadListsAsync();
        SelectedList = Lists.FirstOrDefault();
        _suppressAutoLoad = false;
        FillItems();
    }

    partial void OnSelectedListChanged(Shortlist? value)
    {
        if (_suppressAutoLoad) return;
        FillItems();
    }

    private async Task LoadListsAsync()
    {
        var id = SelectedList?.Id;
        var lists = await _shortlists.GetAllAsync();
        Lists.Clear();
        foreach (var list in lists) Lists.Add(list);
        if (id != null) SelectedList = Lists.FirstOrDefault(l => l.Id == id.Value) ?? Lists.FirstOrDefault();
    }

    private void FillItems()
    {
        Items.Clear();
        if (SelectedList == null) { CountText = ""; return; }
        foreach (var item in SelectedList.Items.OrderByDescending(i => i.AddedAt))
            Items.Add(new ShortlistItemRow(item.PlayerId, item.Player?.FullName ?? "Joueur",
                string.IsNullOrWhiteSpace(item.Reason) ? "—" : item.Reason!,
                item.AddedAt.ToLocalTime().ToString("dd/MM/yyyy")));
        CountText = $"{Items.Count} joueur(s) dans « {SelectedList.Name} »";
    }

    [RelayCommand]
    private async Task CreateAsync()
    {
        if (await _dialogs.ShowDialogAsync<ShortlistDialogViewModel>(new ShortlistParameter()))
        {
            await LoadListsAsync();
            SelectedList = Lists.FirstOrDefault();
            FillItems();
        }
    }

    [RelayCommand]
    private async Task RenameAsync(Shortlist? list)
    {
        if (list == null) return;
        if (await _dialogs.ShowDialogAsync<ShortlistDialogViewModel>(new ShortlistParameter(list.Id)))
            await LoadListsAsync();
    }

    [RelayCommand]
    private async Task AddPlayerAsync()
    {
        if (SelectedList == null) return;
        if (await _dialogs.ShowDialogAsync<ShortlistPlayerDialogViewModel>(SelectedList.Id))
            await LoadListsAsync();
    }

    [RelayCommand]
    private async Task RemovePlayerAsync(Guid playerId)
    {
        if (SelectedList == null) return;
        await _shortlists.RemovePlayerAsync(SelectedList.Id, playerId);
        await LoadListsAsync();
    }

    [RelayCommand] private void OpenPlayer(Guid playerId) => _nav.NavigateTo<PlayerProfileViewModel>(playerId);
}
