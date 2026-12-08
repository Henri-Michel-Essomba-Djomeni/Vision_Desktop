using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vision.Application.Scoring;
using Vision.Application.Speech;
using Vision.Desktop.Controls;
using Vision.Desktop.Services;
using Vision.Domain.Enums;

namespace Vision.Desktop.ViewModels;

public sealed record ScoreBreakdownParameter(string PlayerName, ScoreBreakdown Breakdown);

// Ligne chiffree d'une section (libelle a gauche, valeur coloree a droite)
public sealed record BreakdownLineRow(string Label, string ValueText, BadgeKind Kind);

// Ligne d'attribut d'une evaluation (poids, valeur, produit)
public sealed record CaAttributeRow(string Label, string WeightText, string ValueText, string WeightedText);

// En-tete d'une evaluation dans le detail du niveau actuel
public sealed record CaEvaluationRow(
    string Title, string ScoreText, BadgeKind ScoreKind,
    IReadOnlyList<CaAttributeRow> Attributes, string FooterText);

// Page de detail du calcul : chaque formule en francais avec les chiffres reels
public partial class ScoreBreakdownDialogViewModel : ViewModelBase
{
    private static readonly CultureInfo Fr = Labels.Culture;
    private readonly IDialogService _dialogs;
    private readonly ISpeechService _speech;

    [ObservableProperty] private string _playerName = "";
    [ObservableProperty] private BadgeKind _talentKind;
    [ObservableProperty] private string _talentText = "";

    public ObservableCollection<CaEvaluationRow> CaEvaluations { get; } = new();
    public ObservableCollection<BreakdownLineRow> PotentialLines { get; } = new();
    public ObservableCollection<BreakdownLineRow> PerformanceLines { get; } = new();
    [ObservableProperty] private string _performanceEmptyText = "";
    public ObservableCollection<BreakdownLineRow> TalentLines { get; } = new();
    public ObservableCollection<BreakdownLineRow> ConfidenceLines { get; } = new();
    public ObservableCollection<BreakdownLineRow> InjuryLines { get; } = new();
    public ObservableCollection<BreakdownLineRow> ProfileLines { get; } = new();
    [ObservableProperty] private string _recommendationText = "";
    [ObservableProperty] private BadgeKind _recommendationKind;

    private ScoreBreakdown? _breakdown;

    public ScoreBreakdownDialogViewModel(IDialogService dialogs, ISpeechService speech)
    {
        _dialogs = dialogs;
        _speech = speech;
        Title = "Détail du calcul";
    }

    public override Task InitializeAsync(object? parameter)
    {
        if (parameter is ScoreBreakdownParameter init)
        {
            PlayerName = init.PlayerName;
            _breakdown = init.Breakdown;
            BuildRows(init.Breakdown);
        }
        return Task.CompletedTask;
    }

    private void BuildRows(ScoreBreakdown b)
    {
        TalentText = $"{b.Result.TalentScore.ToString("0.0", Fr)} / 100";
        TalentKind = Mappers.ScoreKind(b.Result.TalentScore);

        foreach (var evaluation in b.CurrentAbility.Evaluations)
        {
            CaEvaluations.Add(new CaEvaluationRow(
                evaluation.Date.ToString("dd/MM/yyyy", Fr),
                evaluation.EvaluationScore.ToString("0.0", Fr),
                Mappers.ScoreKind(evaluation.EvaluationScore),
                evaluation.Attributes.Select(a => new CaAttributeRow(
                    Labels.Attribute(a.Attribute),
                    a.Weight.ToString("0.##", Fr),
                    a.Value.ToString("0", Fr),
                    a.Weighted.ToString("0.0", Fr))).ToList(),
                $"Somme pondérée {evaluation.WeightedSum.ToString("0.0", Fr)} ÷ total des poids {evaluation.TotalWeight.ToString("0.##", Fr)}"
                + $" · coefficient de récence {evaluation.RecencyCoefficient.ToString("0.00", Fr)}"
                + $" (effectif {evaluation.EffectiveCoefficient.ToString("0.00", Fr)})"));
        }
        if (CaEvaluations.Count == 0)
            CaEvaluations.Add(new CaEvaluationRow(
                "Aucune évaluation", "0,0", BadgeKind.Neutral, [], "Le niveau actuel est donc de 0."));

        var p = b.Potential;
        PotentialLines.Add(new("Ton niveau actuel", Fmt(p.CurrentAbility), Mappers.ScoreKind(p.CurrentAbility)));
        PotentialLines.Add(new("Âge", $"{p.Age} ans", BadgeKind.Neutral));
        PotentialLines.Add(new("Marge d'âge (potentiel lié à l'âge)", $"+{p.AgeMargin} pts", BadgeKind.Info));
        PotentialLines.Add(new("Pente des évaluations (par 6 mois)",
            p.SlopePer6Months.HasValue ? $"{Fmt(p.SlopePer6Months.Value)} pts" : "non mesurable", BadgeKind.Neutral));
        PotentialLines.Add(new("Facteur de tendance", p.TrendFactor.ToString("0.00", Fr), BadgeKind.Info));
        PotentialLines.Add(new("Formule", $"Niveau + marge × (0,5 + 0,5 × facteur) = {Fmt(p.CurrentAbility)} + {p.AgeMargin} × (0,5 + 0,5 × {p.TrendFactor.ToString("0.00", Fr)})", BadgeKind.Neutral));
        PotentialLines.Add(new("Potentiel", Fmt(p.Result), Mappers.ScoreKind(p.Result)));

        if (b.Performance is { } perf)
        {
            PerformanceLines.Add(new("Matchs retenus (≥ 20 min, 10 derniers)", perf.MatchesUsed.ToString(Fr), BadgeKind.Neutral));
            PerformanceLines.Add(new("Note moyenne × 10", Fmt(perf.RatingScore), Mappers.ScoreKind(perf.RatingScore)));
            if (perf.IsGoalkeeper)
            {
                PerformanceLines.Add(new("Arrêts", perf.Saves.ToString(Fr), BadgeKind.Info));
                PerformanceLines.Add(new("Buts encaissés", perf.GoalsConceded.ToString(Fr), BadgeKind.Neutral));
                PerformanceLines.Add(new("Score des arrêts", Fmt(perf.SaveScore!.Value), Mappers.ScoreKind(perf.SaveScore.Value)));
                PerformanceLines.Add(new("Poids (note / arrêts)", "50 % / 50 %", BadgeKind.Neutral));
            }
            else
            {
                PerformanceLines.Add(new("Productivité brute par 90 (buts + 0,7×passes déc. + 0,15×passes clés)",
                    perf.ProductivityRaw!.Value.ToString("0.00", Fr), BadgeKind.Neutral));
                PerformanceLines.Add(new("Score de productivité (vs référence du poste)",
                    Fmt(perf.ProductivityScore!.Value), Mappers.ScoreKind(perf.ProductivityScore.Value)));
                PerformanceLines.Add(new("Activité défensive par 90 (tacles + interceptions)",
                    perf.DefensiveRaw!.Value.ToString("0.00", Fr), BadgeKind.Neutral));
                PerformanceLines.Add(new("Score défensif (vs référence du poste)",
                    Fmt(perf.DefensiveScore!.Value), Mappers.ScoreKind(perf.DefensiveScore.Value)));
                PerformanceLines.Add(new(perf.PassesIgnored
                        ? "Précision de passes (ignorée : moins de 20 passes)"
                        : "Précision de passes",
                    perf.PassAccuracy.HasValue ? $"{Fmt(perf.PassAccuracy.Value)} %" : "ignorée", BadgeKind.Neutral));
                PerformanceLines.Add(new("Poids du poste (note/produ./déf./passes)",
                    $"{Pct(perf.WeightRating)} / {Pct(perf.WeightProductivity!.Value)} / {Pct(perf.WeightDefense!.Value)} / {Pct(perf.WeightAccuracy!.Value)}",
                    BadgeKind.Neutral));
            }
            PerformanceLines.Add(new("Performance", Fmt(perf.Result), Mappers.ScoreKind(perf.Result)));
        }
        else
        {
            PerformanceEmptyText = "Aucun match d'au moins 20 minutes : la performance n'entre pas dans le score de talent (les deux autres coefficients sont renormalisés).";
        }

        var t = b.Talent;
        TalentLines.Add(new("Coefficient du niveau actuel", Fmt(t.WeightCurrent), BadgeKind.Neutral));
        TalentLines.Add(new("Coefficient du potentiel", Fmt(t.WeightPotential), BadgeKind.Neutral));
        TalentLines.Add(new("Coefficient de la performance",
            t.PerformanceUsed ? Fmt(t.WeightPerformance!.Value) : "non utilisé (renormalisé)", BadgeKind.Neutral));
        TalentLines.Add(new("Formule",
            t.PerformanceUsed
                ? $"{Fmt(t.WeightCurrent)} × {Fmt(t.CurrentAbility)} + {Fmt(t.WeightPotential)} × {Fmt(t.Potential)} + {Fmt(t.WeightPerformance!.Value)} × {Fmt(t.Performance!.Value)}"
                : $"({Fmt(t.WeightCurrent)} × {Fmt(t.CurrentAbility)} + {Fmt(t.WeightPotential)} × {Fmt(t.Potential)}) ÷ ({Fmt(t.WeightCurrent)} + {Fmt(t.WeightPotential)})",
            BadgeKind.Neutral));
        TalentLines.Add(new("Score de talent", Fmt(t.Result), Mappers.ScoreKind(t.Result)));

        var c = b.Confidence;
        ConfidenceLines.Add(new("Évaluations (au moins 3)", $"+{Fmt(c.EvaluationsTerm)}", BadgeKind.Success));
        ConfidenceLines.Add(new("Matchs (au moins 10)", $"+{Fmt(c.MatchesTerm)}", BadgeKind.Success));
        ConfidenceLines.Add(new("Minutes jouées (au moins 900)", $"+{Fmt(c.MinutesTerm)}", BadgeKind.Success));
        ConfidenceLines.Add(new("Confiance", c.Result.ToString("P0", Fr),
            c.Result >= 0.5 ? BadgeKind.Success : BadgeKind.Warning));

        var r = b.InjuryRisk;
        InjuryLines.Add(new("Blessures sur 12 mois (×10)", $"+{10 * r.InjuriesLast12Months}", BadgeKind.Warning));
        InjuryLines.Add(new("Jours perdus sur 12 mois (×0,3)", $"+{Fmt(0.3 * r.DaysLost12Months)}", BadgeKind.Warning));
        InjuryLines.Add(new("Zones récidivantes (×12)", $"+{12 * r.RecurrentZones}", BadgeKind.Warning));
        InjuryLines.Add(new("Risque lié à l'âge", $"+{Fmt(r.AgeRisk)}", BadgeKind.Neutral));
        InjuryLines.Add(new($"Risque de blessure — niveau {Mappers.RiskShortText(r.Level)}",
            Fmt(r.Result), Mappers.RiskKind(r.Level)));

        foreach (var rule in b.Profile.Rules)
        {
            var matched = rule.Matched && rule.Rule == b.Profile.WinningRule;
            ProfileLines.Add(new BreakdownLineRow(
                (matched ? "▶ " : "") + rule.Rule,
                rule.Matched ? "Vrai" : "Faux",
                matched ? BadgeKind.Success : rule.Matched ? BadgeKind.Info : BadgeKind.Neutral));
        }

        RecommendationText = b.Recommendation.Rule;
        RecommendationKind = Mappers.RecommendationKind(b.Recommendation.Value);
    }

    private static string Fmt(double value) => value.ToString("0.0", Fr);
    private static string Pct(double weight) => weight.ToString("P0", Fr);

    // Lecture vocale facultative du resume chiffre
    [RelayCommand]
    private async Task ListenAsync()
    {
        if (_breakdown == null) return;
        if (!_speech.HasFrenchVoice)
        {
            _dialogs.ShowMessage("Lecture vocale",
                "Aucune voix française installée. Ouvrez Paramètres Windows > Heure et langue > Voix pour en ajouter une.");
            return;
        }

        _speech.SelectedVoice = _speech.FrenchVoices.FirstOrDefault();
        _speech.Rate = 1.0;
        var b = _breakdown;
        await _speech.SpeakAsync(
        [
            new SpeechSegment("resume", $"Détail du calcul de {PlayerName}."),
            new SpeechSegment("niveau", $"Niveau actuel {Fmt(b.Result.CurrentAbility)} sur 100."),
            new SpeechSegment("potentiel", $"Potentiel {Fmt(b.Result.Potential)} sur 100."),
            new SpeechSegment("performance", b.Result.Performance.HasValue
                ? $"Performance {Fmt(b.Result.Performance.Value)} sur 100."
                : "Performance non calculée faute de matchs."),
            new SpeechSegment("talent", $"Score de talent {Fmt(b.Result.TalentScore)} sur 100."),
            new SpeechSegment("confiance", $"Confiance {b.Result.Confidence:P0}."),
            new SpeechSegment("risque", $"Risque de blessure {Fmt(b.Result.InjuryRisk)} sur 100."),
            new SpeechSegment("profil", $"Profil : {Labels.Profile(b.Result.Profile)}."),
            new SpeechSegment("recommandation", b.Recommendation.Rule)
        ]);
    }

    [RelayCommand]
    private void Close() => RequestClose(true);
}
