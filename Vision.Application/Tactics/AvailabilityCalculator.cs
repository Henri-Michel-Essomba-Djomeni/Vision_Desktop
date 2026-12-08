namespace Vision.Application.Tactics;

// Disponibilite d'un joueur pour une composition : blessure active =
// indisponible ; risque eleve ou charge excessive = reserve ; sinon disponible
public static class AvailabilityCalculator
{
    // Seuil par defaut du risque eleve (aligné sur InjuryHighThreshold par defaut)
    public const double DefaultHighRiskThreshold = 55;
    public const int MaxMinutesLast7Days = 270;

    public static AvailabilityResult Calculate(PlayerAvailabilityInput input,
        double highRiskThreshold = DefaultHighRiskThreshold)
    {
        if (input.HasActiveInjury)
            return new AvailabilityResult(AvailabilityStatus.Unavailable, "Blessure active");
        if (input.InjuryRisk >= highRiskThreshold)
            return new AvailabilityResult(AvailabilityStatus.Reserve,
                $"Risque de blessure élevé ({Math.Round(input.InjuryRisk)} sur 100)");
        if (input.MinutesLast7Days > MaxMinutesLast7Days)
            return new AvailabilityResult(AvailabilityStatus.Reserve,
                $"Charge élevée : {input.MinutesLast7Days} minutes sur 7 jours");
        return new AvailabilityResult(AvailabilityStatus.Available, "Disponible");
    }
}
