using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.Services;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

// Une ligne d'attribut note par le scout
public partial class AttributeInput : ObservableObject
{
    public AttributeInput(AttributeKey key, string label, string group, int value)
    {
        Key = key; Label = label; Group = group; Value = value;
    }

    public AttributeKey Key { get; }
    public string Label { get; }
    public string Group { get; }

    [ObservableProperty] private int _value;
}

public class AttributeGroup
{
    public AttributeGroup(string name, IReadOnlyList<AttributeInput> items) { Name = name; Items = items; }
    public string Name { get; }
    public IReadOnlyList<AttributeInput> Items { get; }
}

// Valeurs proposees a l'ouverture du dialogue (analyse IA video) :
// rien n'est enregistre tant que le staff n'a pas clique sur Enregistrer.
public sealed record EvaluationPreset(Guid PlayerId, EvaluationContext Context,
    IReadOnlyDictionary<AttributeKey, int> Values, string? Comment);

public partial class EvaluationViewModel : ViewModelBase
{
    private readonly IEvaluationService _evaluations;
    private readonly IPlayerService _players;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly ISessionService _session;
    private Guid _playerId;
    private Position _position;
    private PlayerScoringInput _input = new();
    private ScoringConfig _config = new();

    public EvaluationViewModel(IEvaluationService evaluations, IPlayerService players, IScoringEngine engine,
        ISettingsService settings, ISessionService session)
    {
        _evaluations = evaluations;
        _players = players;
        _engine = engine;
        _settings = settings;
        _session = session;
    }

    [ObservableProperty] private string _playerName = "";
    [ObservableProperty] private DateTime _date = DateTime.Today;
    [ObservableProperty] private EvaluationContext _context = EvaluationContext.Match;
    [ObservableProperty] private string _comment = "";
    [ObservableProperty] private double _previewCurrentAbility;
    [ObservableProperty] private string _previewText = "–";
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<AttributeGroup> Groups { get; } = new();
    public IReadOnlyList<Option<EvaluationContext>> Contexts { get; } = new List<Option<EvaluationContext>>
    {
        new("Match", EvaluationContext.Match),
        new("Entraînement", EvaluationContext.Training),
        new("Vidéo", EvaluationContext.Video)
    };

    public override async Task InitializeAsync(object? parameter)
    {
        var preset = parameter as EvaluationPreset;
        var id = parameter switch
        {
            Guid playerId => playerId,
            EvaluationPreset p => p.PlayerId,
            _ => Guid.Empty
        };
        if (id == Guid.Empty) return;
        _playerId = id;
        var player = await _players.GetByIdAsync(id);
        if (player == null) return;
        _position = player.PrimaryPosition;
        PlayerName = player.FullName;
        Title = $"Nouvelle évaluation — {PlayerName}";

        _input = await _players.BuildScoringInputAsync(id, DateTime.Today);
        _config = await _settings.GetConfigAsync();

        var history = await _evaluations.GetHistoryAsync(id);
        var last = history.OrderByDescending(e => e.Date).FirstOrDefault();
        var defaults = last?.Scores.ToDictionary(s => s.Attribute, s => s.Value)
                       ?? new Dictionary<AttributeKey, int>();

        // Pre-remplissage IA (valide manuellement par le staff avant enregistrement)
        if (preset != null)
        {
            Context = preset.Context;
            if (!string.IsNullOrWhiteSpace(preset.Comment)) Comment = preset.Comment;
            foreach (var (key, value) in preset.Values)
                defaults[key] = Math.Clamp(value, 0, 100);
        }

        var all = new List<(string Group, AttributeKey Key)>
        {
            ("Technique", AttributeKey.Finishing), ("Technique", AttributeKey.Passing),
            ("Technique", AttributeKey.Dribbling), ("Technique", AttributeKey.BallControl),
            ("Technique", AttributeKey.Crossing),
            ("Physique", AttributeKey.Pace), ("Physique", AttributeKey.Stamina),
            ("Physique", AttributeKey.Strength), ("Physique", AttributeKey.Agility),
            ("Physique", AttributeKey.Jumping),
            ("Mental", AttributeKey.Vision), ("Mental", AttributeKey.Decisions),
            ("Mental", AttributeKey.Composure), ("Mental", AttributeKey.WorkRate),
            ("Mental", AttributeKey.Leadership),
            ("Défense", AttributeKey.Tackling), ("Défense", AttributeKey.Marking),
            ("Défense", AttributeKey.Interception)
        };
        if (_position == Position.Goalkeeper)
            all.AddRange(new[]
            {
                ("Gardien", AttributeKey.Reflexes), ("Gardien", AttributeKey.Handling),
                ("Gardien", AttributeKey.AerialCommand), ("Gardien", AttributeKey.Distribution)
            });

        var names = new Dictionary<string, string>
        {
            ["Technique"] = "Technique", ["Physique"] = "Physique",
            ["Mental"] = "Mental", ["Défense"] = "Défense", ["Gardien"] = "Gardien"
        };
        Groups.Clear();
        foreach (var name in new[] { "Technique", "Physique", "Mental", "Défense", "Gardien" })
        {
            var items = all.Where(x => x.Group == name)
                .Select(x => new AttributeInput(x.Key, Labels.Attribute(x.Key), names[name],
                    defaults.GetValueOrDefault(x.Key, 60)))
                .ToList();
            if (items.Count == 0) continue;
            foreach (var item in items) item.PropertyChanged += OnInputChanged;
            Groups.Add(new AttributeGroup(names[name], items));
        }
        UpdatePreview();
    }

    private void OnInputChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AttributeInput.Value)) UpdatePreview();
    }

    private IEnumerable<AttributeInput> Inputs => Groups.SelectMany(g => g.Items);

    private void UpdatePreview()
    {
        var values = Inputs.ToDictionary(i => i.Key, i => i.Value);
        if (values.Count == 0) return;
        var preview = new PlayerScoringInput
        {
            AsOf = Date.Date,
            Age = _input.Age,
            Position = _position,
            Evaluations = _input.Evaluations.Concat(new[]
            {
                new EvaluationSnapshot { Date = Date.Date, Values = values }
            }).ToList(),
            Matches = _input.Matches,
            Injuries = _input.Injuries,
            PeerAverages = _input.PeerAverages
        };
        var score = _engine.Compute(preview, _config);
        PreviewCurrentAbility = score.CurrentAbility;
        PreviewText = $"Niveau estimé : {Math.Round(score.CurrentAbility)} / 100";
    }

    partial void OnDateChanged(DateTime value) => UpdatePreview();

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_session.CurrentUser == null) { ErrorText = "Session expirée, reconnectez-vous."; return; }
        var evaluation = new Evaluation
        {
            PlayerId = _playerId,
            EvaluatorId = _session.CurrentUser.Id,
            Date = Date.Date,
            Context = Context,
            Comment = string.IsNullOrWhiteSpace(Comment) ? null : Comment.Trim(),
            Scores = Inputs.Select(i => new EvaluationScore { Attribute = i.Key, Value = i.Value }).ToList()
        };
        try
        {
            await _evaluations.AddAsync(evaluation);
            RequestClose(true);
        }
        catch (Exception ex) { ErrorText = "Enregistrement impossible : " + ex.Message; }
    }

    [RelayCommand] private void Cancel() => RequestClose(false);
}
