using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Controls;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public partial class ComparisonSlot : ObservableObject
{
    public ComparisonSlot(string colorHex) => ColorHex = colorHex;
    public string ColorHex { get; }
    // SelectedValue (Guid?) pour eviter les problemes de reference des objets Option
    [ObservableProperty] private Guid? _selectedValue;
}

public record ComparisonLegendRow(string Name, string ColorHex, string Detail);
public record ComparisonWinSegment(string Name, string ColorHex, double Width, string Text);
public record ComparisonEdgeRow(string Text);

public class ComparisonStatRow
{
    public string Label { get; init; } = "";
    public string Value1 { get; init; } = "";
    public string Value2 { get; init; } = "";
    public string Value3 { get; init; } = "";
    public bool Best1 { get; init; }
    public bool Best2 { get; init; }
    public bool Best3 { get; init; }
}

public partial class ComparisonViewModel : ViewModelBase
{
    // Couleurs demandees pour les trois series du radar
    private static readonly string[] SeriesColors = { "#38BDF8", "#F59E0B", "#F43F5E" };
    private readonly IComparisonService _comparison;
    private readonly IPlayerService _players;
    private bool _suppressAuto;

    public ComparisonViewModel(IComparisonService comparison, IPlayerService players)
    {
        _comparison = comparison;
        _players = players;
        Title = "Comparateur";
        foreach (var color in SeriesColors)
        {
            var slot = new ComparisonSlot(color);
            // Comparaison automatique a chaque changement de selection
            slot.PropertyChanged += OnSlotChanged;
            Slots.Add(slot);
        }
    }

    [ObservableProperty] private IReadOnlyList<string> _radarAxes = Array.Empty<string>();
    [ObservableProperty] private IReadOnlyList<RadarSeries> _radarSeries = Array.Empty<RadarSeries>();
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Option<Guid>> Players { get; } = new();
    public ObservableCollection<ComparisonSlot> Slots { get; } = new();
    public ObservableCollection<ComparisonLegendRow> Legend { get; } = new();
    public ObservableCollection<ComparisonWinSegment> Wins { get; } = new();
    public ObservableCollection<ComparisonEdgeRow> Edges { get; } = new();
    public ObservableCollection<ComparisonStatRow> Stats { get; } = new();

    public override async Task InitializeAsync(object? parameter)
    {
        var list = await _players.GetListAsync(new PlayerFilter());
        Players.Clear();
        foreach (var p in list) Players.Add(new Option<Guid>(p.FullName, p.Id));
        if (parameter is Guid id && Players.Count > 0)
        {
            _suppressAuto = true;
            Slots[0].SelectedValue = Players.FirstOrDefault(o => o.Value == id)?.Value ?? Players[0].Value;
            _suppressAuto = false;
        }
        await CompareAsync();
    }

    // Refuse un joueur deja present dans une autre ligne puis relance la comparaison
    private void OnSlotChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ComparisonSlot.SelectedValue) || _suppressAuto) return;

        if (sender is ComparisonSlot changed && changed.SelectedValue is Guid id)
        {
            var duplicate = Slots.FirstOrDefault(s => !ReferenceEquals(s, changed) && s.SelectedValue == id);
            if (duplicate != null)
            {
                _suppressAuto = true;
                changed.SelectedValue = null;
                _suppressAuto = false;
                // On restaure l'affichage precedent et on signale le refus
                ErrorText = "Ce joueur est déjà sélectionné dans une autre ligne.";
                return;
            }
        }

        _ = CompareAsync();
    }

    [RelayCommand]
    private async Task CompareAsync()
    {
        var ids = Slots.Select(s => s.SelectedValue ?? Guid.Empty)
            .Where(id => id != Guid.Empty).ToList();
        if (ids.Count < 2)
        {
            ErrorText = "Sélectionnez au moins deux joueurs pour comparer.";
            CountText = "";
            RadarSeries = Array.Empty<RadarSeries>();
            Legend.Clear();
            Wins.Clear();
            Edges.Clear();
            Stats.Clear();
            return;
        }

        try
        {
            var result = await _comparison.CompareAsync(ids);
            ErrorText = "";
            CountText = $"{result.Players.Count} joueur(s) comparé(s)";
            RadarAxes = result.Axes;
            RadarSeries = result.Players.Select((p, i) => new RadarSeries
            {
                Name = p.FullName, ColorHex = SeriesColors[i], Values = p.AxisValues
            }).ToList();

            Legend.Clear();
            for (int i = 0; i < result.Players.Count; i++)
            {
                var p = result.Players[i];
                Legend.Add(new ComparisonLegendRow(p.FullName, SeriesColors[i],
                    $"{Labels.Position(p.Position)} · {p.Age} ans"));
            }

            Wins.Clear();
            int total = Math.Max(1, result.AttributesWon.Sum());
            for (int i = 0; i < result.Players.Count; i++)
            {
                int count = result.AttributesWon[i];
                Wins.Add(new ComparisonWinSegment(result.Players[i].FullName, SeriesColors[i],
                    70 + 240.0 * count / total, $"{result.Players[i].FullName} : {count} axe(s)"));
            }

            Edges.Clear();
            foreach (var edge in result.BiggestEdges) Edges.Add(new ComparisonEdgeRow(edge.Text));

            BuildStats(result.Players);
        }
        catch (Exception ex) { ErrorText = "Comparaison impossible : " + ex.Message; }
    }

    private void BuildStats(IReadOnlyList<ComparisonPlayer> players)
    {
        Stats.Clear();
        var culture = Labels.Culture;

        void Add(string label, Func<ComparisonPlayer, double?> value, bool higherIsBetter, string format)
        {
            var values = new double?[3];
            for (int i = 0; i < 3; i++) values[i] = i < players.Count ? value(players[i]) : null;
            int best = -1;
            for (int i = 0; i < 3; i++)
            {
                if (values[i] == null) continue;
                if (best < 0 || (higherIsBetter
                        ? values[i]!.Value > values[best]!.Value
                        : values[i]!.Value < values[best]!.Value))
                    best = i;
            }
            Stats.Add(new ComparisonStatRow
            {
                Label = label,
                Value1 = values[0]?.ToString(format, culture) ?? "—",
                Value2 = values[1]?.ToString(format, culture) ?? "—",
                Value3 = values[2]?.ToString(format, culture) ?? "—",
                Best1 = best == 0, Best2 = best == 1, Best3 = best == 2
            });
        }

        Add("Niveau", p => p.Score.CurrentAbility, true, "0.0");
        Add("Potentiel", p => p.Score.Potential, true, "0.0");
        Add("Performance", p => p.Score.Performance, true, "0.0");
        Add("Talent", p => p.Score.TalentScore, true, "0.0");
        Add("Confiance", p => p.Score.Confidence * 100, true, "0");
        Add("Risque", p => p.Score.InjuryRisk, false, "0.0");
        Add("Buts / 90", p => p.GoalsPer90, true, "0.00");
        Add("Passes déc. / 90", p => p.AssistsPer90, true, "0.00");
    }
}
