using System.ComponentModel.DataAnnotations;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class PlayerEditViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private Guid? _editingId;

    public PlayerEditViewModel(IPlayerService players) => _players = players;

    [ObservableProperty, NotifyDataErrorInfo, Required(ErrorMessage = "Le prénom est obligatoire.")]
    private string _firstName = "";

    [ObservableProperty, NotifyDataErrorInfo, Required(ErrorMessage = "Le nom est obligatoire.")]
    private string _lastName = "";

    [ObservableProperty, NotifyDataErrorInfo, Required(ErrorMessage = "La date de naissance est obligatoire.")]
    private DateTime? _dateOfBirth;

    [ObservableProperty] private string _nationality = "Camerounaise";

    [ObservableProperty, NotifyDataErrorInfo, Range(140, 220, ErrorMessage = "La taille doit être comprise entre 140 et 220 cm.")]
    private int _heightCm = 175;

    [ObservableProperty, NotifyDataErrorInfo, Range(40, 130, ErrorMessage = "Le poids doit être compris entre 40 et 130 kg.")]
    private int _weightKg = 70;

    [ObservableProperty] private Foot _preferredFoot = Foot.Right;

    [ObservableProperty, NotifyDataErrorInfo, Required(ErrorMessage = "Le poste principal est obligatoire.")]
    private Position? _primaryPosition;

    [ObservableProperty] private Option<Position?>? _secondaryOption;
    [ObservableProperty] private Option<Guid?>? _clubOption;
    [ObservableProperty] private PlayerStatus _status = PlayerStatus.Tracked;
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Position?>> PrimaryPositions { get; } = new();
    public ObservableCollection<Option<Position?>> SecondaryPositions { get; } = new();
    public ObservableCollection<Option<Guid?>> Clubs { get; } = new();
    public IReadOnlyList<Option<Foot>> Feet { get; } = new List<Option<Foot>>
        { new("Droit", Foot.Right), new("Gauche", Foot.Left), new("Les deux", Foot.Both) };
    public IReadOnlyList<Option<PlayerStatus>> Statuses { get; } = new List<Option<PlayerStatus>>
    {
        new("Suivi", PlayerStatus.Tracked), new("Dans l'effectif", PlayerStatus.InSquad), new("Shortlist", PlayerStatus.Shortlisted)
    };

    public override async Task InitializeAsync(object? parameter)
    {
        foreach (var p in Enum.GetValues<Position>())
        {
            PrimaryPositions.Add(new(Labels.Position(p), p));
            SecondaryPositions.Add(new(Labels.Position(p), p));
        }
        SecondaryPositions.Insert(0, new("Aucun", null));
        Clubs.Add(new("Sans club", null));
        foreach (var c in await _players.GetClubsAsync()) Clubs.Add(new(c.Name, c.Id));
        SecondaryOption = SecondaryPositions[0];
        ClubOption = Clubs[0];

        if (parameter is Guid id)
        {
            var p = await _players.GetByIdAsync(id);
            if (p == null) return;
            _editingId = id;
            Title = "Modifier le joueur";
            FirstName = p.FirstName; LastName = p.LastName; DateOfBirth = p.DateOfBirth; Nationality = p.Nationality;
            HeightCm = p.HeightCm; WeightKg = p.WeightKg; PreferredFoot = p.PreferredFoot;
            PrimaryPosition = p.PrimaryPosition;
            SecondaryOption = SecondaryPositions.First(o => o.Value == p.SecondaryPosition);
            ClubOption = Clubs.FirstOrDefault(o => o.Value == p.CurrentClubId) ?? Clubs[0]; Status = p.Status == PlayerStatus.Archived ? PlayerStatus.Tracked : p.Status;
        }
        else Title = "Nouveau joueur";
        ClearErrors();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ValidateAllProperties();
        var errors = GetErrors().Select(e => e.ErrorMessage ?? "").Where(m => m.Length > 0).Distinct().ToList();
        if (DateOfBirth != null && DateOfBirth.Value.Date >= DateTime.Today)
            errors.Add("La date de naissance doit être dans le passé.");
        if (errors.Count > 0) { ErrorText = string.Join("\n", errors); return; }

        var player = new Player
        {
            Id = _editingId ?? Guid.NewGuid(),
            FirstName = FirstName.Trim(), LastName = LastName.Trim(), DateOfBirth = DateOfBirth!.Value.Date,
            Nationality = Nationality.Trim(), HeightCm = HeightCm, WeightKg = WeightKg, PreferredFoot = PreferredFoot,
            PrimaryPosition = PrimaryPosition!.Value, SecondaryPosition = SecondaryOption?.Value,
            CurrentClubId = ClubOption?.Value, Status = Status
        };
        try
        {
            if (_editingId == null) await _players.CreateAsync(player); else await _players.UpdateAsync(player);
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}
