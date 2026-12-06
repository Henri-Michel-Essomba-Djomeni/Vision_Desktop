using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Ligne affichee dans le centre de notifications
public sealed record NotificationRow(Guid Id, NotificationType Type, string Title, string Summary,
    string TimeText, bool IsUnread, BadgeKind PriorityKind, NotificationTargetKind TargetKind, Guid? TargetId);

// Groupe de dates (Aujourd'hui / Hier / Plus ancien)
public sealed class NotificationGroup
{
    public string Label { get; }
    public ObservableCollection<NotificationRow> Items { get; } = new();
    public NotificationGroup(string label) => Label = label;
}

// Etat du panneau lateral et rafraichissement (connexion + toutes les 15 minutes)
public partial class NotificationCenterViewModel : ObservableObject
{
    private readonly INotificationService _service;
    private readonly INotificationGenerator _generator;
    private readonly INavigationService _nav;
    private readonly ICurrentUserContext _user;
    private readonly DispatcherTimer _timer;

    public NotificationCenterViewModel(INotificationService service, INotificationGenerator generator,
        INavigationService nav, ICurrentUserContext user)
    {
        _service = service;
        _generator = generator;
        _nav = nav;
        _user = user;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        _timer.Tick += async (_, _) => await RefreshAsync(true);
    }

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private int _unreadCount;
    [ObservableProperty] private bool _hasUnread;
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _filterKey = "all";
    [ObservableProperty] private string _emptyTitle = "Vous êtes à jour";
    [ObservableProperty] private string _emptyText = "Aucune nouvelle notification pour le moment.";

    public ObservableCollection<NotificationGroup> Groups { get; } = new();

    // Lance le generateur puis le rafraichissement periodique
    public async Task StartAsync()
    {
        _timer.Stop();
        await RefreshAsync(true);
        if (_user.IsAuthenticated) _timer.Start();
    }

    // Deconnexion : on vide le panneau et on arrete le minuteur
    public void Stop()
    {
        _timer.Stop();
        IsOpen = false;
        Groups.Clear();
        UnreadCount = 0;
        HasUnread = false;
        IsEmpty = true;
        FilterKey = "all";
    }

    [RelayCommand]
    private async Task ToggleAsync()
    {
        IsOpen = !IsOpen;
        if (IsOpen) await RefreshAsync(false);
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private async Task SetFilterAsync(string key)
    {
        FilterKey = key;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task MarkAllReadAsync()
    {
        if (!_user.IsAuthenticated) return;
        await _service.MarkAllReadAsync();
        await LoadAsync();
    }

    [RelayCommand]
    private async Task OpenAsync(NotificationRow? row)
    {
        if (row == null) return;
        try { await _service.MarkReadAsync(row.Id); }
        catch { /* une notification deja supprimee ne doit pas bloquer */ }

        IsOpen = false;
        await LoadAsync();

        switch (row.TargetKind)
        {
            case NotificationTargetKind.Player:
            case NotificationTargetKind.Evaluation:
                if (row.TargetId is Guid playerId) _nav.NavigateTo<PlayerProfileViewModel>(playerId);
                break;
            case NotificationTargetKind.Contract:
                if (row.TargetId is Guid contractPlayerId) _nav.NavigateTo<CareerViewModel>(contractPlayerId);
                break;
            case NotificationTargetKind.Injury:
                if (row.TargetId is Guid injuryPlayerId) _nav.NavigateTo<MedicalViewModel>(injuryPlayerId);
                break;
        }
    }

    private async Task RefreshAsync(bool generate)
    {
        if (!_user.IsAuthenticated)
        {
            Stop();
            return;
        }

        if (generate)
        {
            try { await _generator.GenerateAsync(); }
            catch { /* le panneau reste utilisable meme si la generation echoue */ }
        }
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (!_user.IsAuthenticated)
        {
            Stop();
            return;
        }

        try
        {
            IsBusy = true;
            var filter = FilterKey switch
            {
                "unread" => NotificationFilter.Unread,
                "alerts" => NotificationFilter.Alerts,
                _ => NotificationFilter.All
            };

            var list = await _service.GetForUserAsync(filter);
            UnreadCount = await _service.CountUnreadAsync();
            HasUnread = UnreadCount > 0;
            IsEmpty = list.Count == 0;

            EmptyTitle = FilterKey == "alerts" ? "Aucune alerte" : "Vous êtes à jour";
            EmptyText = FilterKey switch
            {
                "unread" => "Toutes vos notifications ont été lues.",
                "alerts" => "Aucune alerte ne requiert votre attention.",
                _ => "Aucune nouvelle notification pour le moment."
            };

            BuildGroups(list);
        }
        finally { IsBusy = false; }
    }

    private void BuildGroups(IReadOnlyList<Vision.Domain.Entities.Notification> list)
    {
        Groups.Clear();
        var now = DateTime.Now;
        var today = DateTime.Today;

        AddGroup("Aujourd'hui", list.Where(n => n.CreatedAt.Date == today), now);
        AddGroup("Hier", list.Where(n => n.CreatedAt.Date == today.AddDays(-1)), now);
        AddGroup("Plus ancien", list.Where(n => n.CreatedAt.Date < today.AddDays(-1)), now);
    }

    private void AddGroup(string label, IEnumerable<Vision.Domain.Entities.Notification> source, DateTime now)
    {
        var rows = source.Select(n => new NotificationRow(
            n.Id, n.Type, n.Title, n.Body, Mappers.RelativeTime(n.CreatedAt, now),
            n.ReadAt == null, Mappers.NotificationPriorityKind(n.Priority), n.TargetKind, n.TargetId)).ToList();
        if (rows.Count == 0) return;

        var group = new NotificationGroup(label);
        foreach (var row in rows) group.Items.Add(row);
        Groups.Add(group);
    }
}
