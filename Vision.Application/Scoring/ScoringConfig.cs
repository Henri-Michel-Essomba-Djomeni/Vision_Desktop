using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Tous les poids et seuils du moteur (modifiables dans Parametres)
public class ScoringConfig
{
    // Poids relatifs par poste : la normalisation est faite dans le calcul
    public Dictionary<Position, Dictionary<AttributeKey, double>> Weights { get; set; } = new();

    // Score de talent
    public double WeightCurrent { get; set; } = 0.45;
    public double WeightPotential { get; set; } = 0.30;
    public double WeightPerformance { get; set; } = 0.25;

    // Seuils de classification (6.7) et recommandation (6.9)
    public int YoungMaxAge { get; set; } = 21;
    public int EliteMinAge { get; set; } = 22;
    public double GemMinPotential { get; set; } = 80;
    public double GemMinScore { get; set; } = 65;
    public double EliteMinScore { get; set; } = 80;
    public double RisingMinPotential { get; set; } = 72;
    public double StarterMinScore { get; set; } = 65;
    public double RotationMinScore { get; set; } = 50;
    public double MinConfidence { get; set; } = 0.5;
    public double InjuryModerateThreshold { get; set; } = 25;
    public double InjuryHighThreshold { get; set; } = 55;

    private static readonly (string Key, Func<ScoringConfig, double> Get, Action<ScoringConfig, double> Set)[] Map =
    {
        ("WeightCurrent", c => c.WeightCurrent, (c, v) => c.WeightCurrent = v),
        ("WeightPotential", c => c.WeightPotential, (c, v) => c.WeightPotential = v),
        ("WeightPerformance", c => c.WeightPerformance, (c, v) => c.WeightPerformance = v),
        ("YoungMaxAge", c => c.YoungMaxAge, (c, v) => c.YoungMaxAge = (int)v),
        ("EliteMinAge", c => c.EliteMinAge, (c, v) => c.EliteMinAge = (int)v),
        ("GemMinPotential", c => c.GemMinPotential, (c, v) => c.GemMinPotential = v),
        ("GemMinScore", c => c.GemMinScore, (c, v) => c.GemMinScore = v),
        ("EliteMinScore", c => c.EliteMinScore, (c, v) => c.EliteMinScore = v),
        ("RisingMinPotential", c => c.RisingMinPotential, (c, v) => c.RisingMinPotential = v),
        ("StarterMinScore", c => c.StarterMinScore, (c, v) => c.StarterMinScore = v),
        ("RotationMinScore", c => c.RotationMinScore, (c, v) => c.RotationMinScore = v),
        ("MinConfidence", c => c.MinConfidence, (c, v) => c.MinConfidence = v),
        ("InjuryModerateThreshold", c => c.InjuryModerateThreshold, (c, v) => c.InjuryModerateThreshold = v),
        ("InjuryHighThreshold", c => c.InjuryHighThreshold, (c, v) => c.InjuryHighThreshold = v),
    };

    // Persistance dans ScoringSetting
    public Dictionary<string, double> ToSettings() => Map.ToDictionary(m => m.Key, m => m.Get(this));

    public void ApplySettings(IReadOnlyDictionary<string, double> settings)
    {
        foreach (var m in Map)
            if (settings.TryGetValue(m.Key, out var v)) m.Set(this, v);
    }

    public ScoringConfig Clone()
    {
        var copy = new ScoringConfig();
        copy.ApplySettings(ToSettings());
        foreach (var (pos, weights) in Weights)
            copy.Weights[pos] = new Dictionary<AttributeKey, double>(weights);
        return copy;
    }
}
