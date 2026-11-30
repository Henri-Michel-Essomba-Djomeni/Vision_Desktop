namespace Vision.Application.Scoring;

// Validations pures des parametres (Score de talent et seuils)
public static class SettingsRules
{
    // Somme des trois coefficients : tolérance pour les arrondis des sliders
    public static bool TalentWeightsAreValid(double current, double potential, double performance) =>
        Math.Abs(current + potential + performance - 1.0) < 0.0001;

    public static double TalentWeightSum(double current, double potential, double performance) =>
        current + potential + performance;

    public static bool IsInRange(double value, double min, double max) => value >= min && value <= max;

    public static string Validate(ScoringConfig c)
    {
        var errors = new List<string>();
        if (!TalentWeightsAreValid(c.WeightCurrent, c.WeightPotential, c.WeightPerformance))
            errors.Add("La somme des coefficients du score de talent doit être égale à 1.");
        if (!IsInRange(c.WeightCurrent, 0, 1) || !IsInRange(c.WeightPotential, 0, 1) || !IsInRange(c.WeightPerformance, 0, 1))
            errors.Add("Chaque coefficient doit être compris entre 0 et 1.");
        if (!IsInRange(c.YoungMaxAge, 15, 40) || c.EliteMinAge <= c.YoungMaxAge)
            errors.Add("L'âge « élite » doit être supérieur à l'âge « jeune ».");
        if (!IsInRange(c.MinConfidence, 0, 1))
            errors.Add("La confiance minimale doit être comprise entre 0 et 1.");
        if (!IsInRange(c.GemMinPotential, 0, 100) || !IsInRange(c.GemMinScore, 0, 100) ||
            !IsInRange(c.EliteMinScore, 0, 100) || !IsInRange(c.RisingMinPotential, 0, 100) ||
            !IsInRange(c.StarterMinScore, 0, 100) || !IsInRange(c.RotationMinScore, 0, 100))
            errors.Add("Les seuils de score doivent être compris entre 0 et 100.");
        if (!IsInRange(c.InjuryModerateThreshold, 0, 100) || !IsInRange(c.InjuryHighThreshold, 0, 100) ||
            c.InjuryHighThreshold <= c.InjuryModerateThreshold)
            errors.Add("Le seuil de risque élevé doit être supérieur au seuil modéré (0 à 100).");
        return string.Join("\n", errors);
    }
}
