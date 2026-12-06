using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class MySpaceViewModel : ViewModelBase
{
    private readonly IPlayerService _players;
    private readonly ICurrentUserContext _user;
    private readonly ISettingsService _settings;
    private readonly ITelegramLinkService _link;
    private readonly IDialogService _dialogs;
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

    // Justification structuree affichee par JustificationPanel
    [ObservableProperty] private IReadOnlyList<JustificationItem> _justificationItems = Array.Empty<JustificationItem>();
    [ObservableProperty] private IReadOnlyList<TrendPoint> _trendPoints = Array.Empty<TrendPoint>();

    // Liaison Telegram du compte connecte
    [ObservableProperty] private bool _telegramConfigured;
    [ObservableProperty] private bool _isTelegramLinked;
    [ObservableProperty] private string _telegramStatusText = "Vérification du canal Telegram...";
    [ObservableProperty] private bool _telegramBusy;

    public bool CanLinkTelegram => TelegramConfigured && !IsTelegramLinked;
    public bool CanUnlinkTelegram => IsTelegramLinked;

    public MySpaceViewModel(IPlayerService players, ICurrentUserContext user, ISettingsService settings,
        ITelegramLinkService link, IDialogService dialogs)
    {
        _players = players;
        _user = user;
        _settings = settings;
        _link = link;
        _dialogs = dialogs;
        Title = "Mon espace";
    }

    public override Task InitializeAsync(object? parameter) => LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            await LoadTelegramStatusAsync();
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
            ConfidenceText = Mappers.ConfidenceText(s.Confidence);
            InjuryRisk = s.InjuryRisk;
            InjuryRiskKind = Mappers.RiskKind(s.RiskLevel);
            InjuryRiskText = Mappers.RiskShortText(s.RiskLevel);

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

            JustificationItems = s.Justification;
            var cfg = await _settings.GetConfigAsync();
            var snapshots = p.Evaluations.OrderBy(e => e.Date).Select(e => new EvaluationSnapshot
            {
                Date = e.Date, Values = e.Scores.ToDictionary(x => x.Attribute, x => x.Value)
            });
            TrendPoints = CurrentAbilityCalculator.Series(snapshots, p.PrimaryPosition, cfg)
                .Select(pt => new TrendPoint(pt.Date.ToString("MM/yy", Fr), pt.Score)).ToList();
        }
        catch (Exception ex)
        {
            HasPlayer = false;
            EmptyMessage = ex.Message;
        }
        finally { IsBusy = false; }
    }

    // Statut du canal Telegram pour le compte courant
    private async Task LoadTelegramStatusAsync()
    {
        try
        {
            TelegramConfigured = await _link.IsConfiguredAsync();
            IsTelegramLinked = await _link.IsLinkedAsync(_user.UserId);
            TelegramStatusText = !TelegramConfigured
                ? "Aucun bot Telegram n'est configuré. Un administrateur doit le renseigner dans Paramètres > Intégrations."
                : IsTelegramLinked
                    ? "Votre compte Telegram est lié : vous recevrez aussi les notifications dans Telegram."
                    : "Liez votre compte Telegram pour recevoir aussi les notifications dans l'application Telegram.";
        }
        catch (Exception ex)
        {
            TelegramConfigured = false;
            IsTelegramLinked = false;
            TelegramStatusText = "Liaison Telegram indisponible : " + TelegramRedaction.Redact(ex.Message);
        }
        finally
        {
            OnPropertyChanged(nameof(CanLinkTelegram));
            OnPropertyChanged(nameof(CanUnlinkTelegram));
        }
    }

    [RelayCommand]
    private async Task LinkTelegramAsync()
    {
        if (!TelegramConfigured)
        {
            _dialogs.ShowMessage("Telegram",
                "Aucun bot Telegram n'est configuré. Contactez un administrateur (Paramètres > Intégrations).");
            return;
        }

        await _dialogs.ShowDialogAsync<TelegramLinkDialogViewModel>(
            new TelegramLinkTarget(_user.UserId, _user.CurrentUser?.DisplayName ?? "Mon compte"));
        await LoadTelegramStatusAsync();
    }

    [RelayCommand]
    private async Task UnlinkTelegramAsync()
    {
        if (!_dialogs.Confirm("Délier votre compte Telegram ?")) return;
        try
        {
            TelegramBusy = true;
            await _link.UnlinkAsync(_user.UserId);
            await LoadTelegramStatusAsync();
        }
        catch (Exception ex)
        {
            TelegramStatusText = "Déliaison impossible : " + TelegramRedaction.Redact(ex.Message);
        }
        finally { TelegramBusy = false; }
    }
}
