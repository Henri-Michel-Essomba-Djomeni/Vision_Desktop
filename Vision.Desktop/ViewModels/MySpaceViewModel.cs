using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Desktop.Controls;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class MySpaceViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly ICurrentUserContext _user;
    private readonly ISettingsService _settings;
    private static readonly System.Globalization.CultureInfo Fr = Labels.Culture;

    [ObservableProperty] private bool _hasPlayer;
    [ObservableProperty] private string _emptyMessage = "Aucun joueur n'est lié à votre compte.";
    [ObservableProperty] private string _fullName = "";
    [ObservableProperty] private string _initials = "";
    [ObservableProperty] private string _clubName = "";
    [ObservableProperty] private string _positionText = "";
    [ObservableProperty] private string _ageText = "";
    [ObservableProperty] private string _heightWeightText = "";
    [ObservableProperty] private string _contractText = "";

    [ObservableProperty] private double _currentAbility;
    [ObservableProperty] private double _potential;
    [ObservableProperty] private double _performance;
    [ObservableProperty] private double _talentScore;
    [ObservableProperty] private bool _hasPerformance;

    [ObservableProperty] private string _profileText = "";
    [ObservableProperty] private BadgeKind _profileKind;
    [ObservableProperty] private string _archetype = "";
    [ObservableProperty] private double _confidence;
    [ObservableProperty] private string _confidenceText = "";
    [ObservableProperty] private double _injuryRisk;
    [ObservableProperty] private string _injuryRiskText = "";
    [ObservableProperty] private BadgeKind _injuryRiskKind;

    [ObservableProperty] private IReadOnlyList<string> _radarAxes = Array.Empty<string>();
    [ObservableProperty] private IReadOnlyList<RadarSeries> _radarSeries = Array.Empty<RadarSeries>();

    public MySpaceViewModel(IPlayerService players, ICurrentUserContext user, ISettingsService settings)
    {
        _players = players;
        _user = user;
        _settings = settings;
        Title = "Mon espace";
    }

    public override Task InitializeAsync(object? parameter) => LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            if (_user.PlayerId == null)
            {
                HasPlayer = false;
                EmptyMessage = "Aucun joueur n'est lié à votre compte. Contactez un administrateur.";
                return;
            }

            var data = await _players.GetProfileAsync(_user.PlayerId.Value);
            if (data == null)
            {
                HasPlayer = false;
                EmptyMessage = "Impossible de charger votre profil joueur.";
                return;
            }

            var p = data.Player;
            var s = data.Score;
            var today = DateTime.Today;
            HasPlayer = true;
            FullName = p.FullName;
            Initials = Mappers.Initials(p.FullName);
            ClubName = data.ClubName;
            PositionText = Labels.Position(p.PrimaryPosition);
            AgeText = $"{p.Age(today)} ans";
            HeightWeightText = $"{p.HeightCm} cm · {p.WeightKg} kg";
            ContractText = data.ContractEnd == null ? "Aucun contrat" : $"Contrat jusqu'au {data.ContractEnd.Value.ToString("dd/MM/yyyy", Fr)}";

            CurrentAbility = s.CurrentAbility;
            Potential = s.Potential;
            HasPerformance = s.Performance != null;
            Performance = s.Performance ?? 0;
            TalentScore = s.TalentScore;

            ProfileText = Mappers.ProfileText(s.Profile);
            ProfileKind = Mappers.ProfileKind(s.Profile);
            Archetype = s.Archetype;
            Confidence = s.Confidence * 100;
            ConfidenceText = $"{Math.Round(s.Confidence * 100)} %";
            InjuryRisk = s.InjuryRisk;
            InjuryRiskKind = s.RiskLevel switch
            {
                RiskLevel.High => BadgeKind.Danger,
                RiskLevel.Moderate => BadgeKind.Warning,
                _ => BadgeKind.Success
            };
            InjuryRiskText = s.RiskLevel switch
            {
                RiskLevel.High => "Élevé",
                RiskLevel.Moderate => "Modéré",
                _ => "Faible"
            };

            RadarAxes = data.Attributes.Select(a => Labels.Attribute(a.Key)).ToList();
            RadarSeries =
            [
                new RadarSeries
                {
                    Name = "Moi",
                    Values = data.Attributes.Select(a => a.Value).ToList(),
                    ColorHex = "#2D7FF9"
                }
            ];
        }
        catch (Exception ex)
        {
            HasPlayer = false;
            EmptyMessage = ex.Message;
        }
        finally { IsBusy = false; }
    }
}
