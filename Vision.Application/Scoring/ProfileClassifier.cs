using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Profil, recommandation et style de jeu
public static class ProfileClassifier
{
    private static string N(double v) => v.ToString("0.##", Labels.Culture);

    // La premiere regle verifiee gagne
    public static (PlayerProfile Profile, string Rule) Classify(int age, double potential, double talent, ScoringConfig c)
    {
        if (age <= c.YoungMaxAge && potential >= c.GemMinPotential && talent >= c.GemMinScore)
            return (PlayerProfile.Gem, $"Profil Pépite : âge ≤ {c.YoungMaxAge} ans, potentiel ≥ {N(c.GemMinPotential)} et score global ≥ {N(c.GemMinScore)}.");
        if (age >= c.EliteMinAge && talent >= c.EliteMinScore)
            return (PlayerProfile.ConfirmedElite, $"Profil Élite confirmé : âge ≥ {c.EliteMinAge} ans et score global ≥ {N(c.EliteMinScore)}.");
        if (age <= c.YoungMaxAge && potential >= c.RisingMinPotential)
            return (PlayerProfile.RisingProspect, $"Profil Jeune à suivre : âge ≤ {c.YoungMaxAge} ans et potentiel ≥ {N(c.RisingMinPotential)}.");
        if (talent >= c.StarterMinScore)
            return (PlayerProfile.ReliableStarter, $"Profil Titulaire fiable : score global ≥ {N(c.StarterMinScore)}.");
        if (talent >= c.RotationMinScore)
            return (PlayerProfile.RotationPlayer, $"Profil Joueur de rotation : score global ≥ {N(c.RotationMinScore)}.");
        return (PlayerProfile.LimitedProfile, $"Profil limité : score global inférieur à {N(c.RotationMinScore)}.");
    }

    // Meme classification que Classify, avec le verdict de chaque regle dans l'ordre
    public static (PlayerProfile Profile, string WinningRule, IReadOnlyList<RuleOutcome> Rules) ExplainRules(
        int age, double potential, double talent, ScoringConfig c)
    {
        var checks = new (bool Matched, PlayerProfile Profile, string Rule)[]
        {
            (age <= c.YoungMaxAge && potential >= c.GemMinPotential && talent >= c.GemMinScore,
                PlayerProfile.Gem, $"Profil Pépite : âge ≤ {c.YoungMaxAge} ans, potentiel ≥ {N(c.GemMinPotential)} et score global ≥ {N(c.GemMinScore)}."),
            (age >= c.EliteMinAge && talent >= c.EliteMinScore,
                PlayerProfile.ConfirmedElite, $"Profil Élite confirmé : âge ≥ {c.EliteMinAge} ans et score global ≥ {N(c.EliteMinScore)}."),
            (age <= c.YoungMaxAge && potential >= c.RisingMinPotential,
                PlayerProfile.RisingProspect, $"Profil Jeune à suivre : âge ≤ {c.YoungMaxAge} ans et potentiel ≥ {N(c.RisingMinPotential)}."),
            (talent >= c.StarterMinScore,
                PlayerProfile.ReliableStarter, $"Profil Titulaire fiable : score global ≥ {N(c.StarterMinScore)}."),
            (talent >= c.RotationMinScore,
                PlayerProfile.RotationPlayer, $"Profil Joueur de rotation : score global ≥ {N(c.RotationMinScore)}.")
        };

        var rules = new List<RuleOutcome>();
        foreach (var check in checks)
        {
            rules.Add(new RuleOutcome(check.Rule, check.Matched));
            if (check.Matched)
                return (check.Profile, check.Rule, rules);
        }

        var fallback = $"Profil limité : score global inférieur à {N(c.RotationMinScore)}.";
        rules.Add(new RuleOutcome(fallback, true));
        return (PlayerProfile.LimitedProfile, fallback, rules);
    }

    public static (Recommendation Value, string Rule) Recommend(PlayerProfile profile, double confidence, RiskLevel risk, ScoringConfig c)
    {
        switch (profile)
        {
            case PlayerProfile.Gem:
            case PlayerProfile.ConfirmedElite:
                if (risk == RiskLevel.High)
                    return (Recommendation.FollowClosely, "À suivre de près : excellent profil, mais risque de blessure élevé (avertissement médical).");
                if (confidence < c.MinConfidence)
                    return (Recommendation.CompleteData, $"Données à compléter avant toute décision : confiance inférieure à {N(c.MinConfidence)}.");
                return (Recommendation.Recruit, $"Recrutement conseillé : confiance ≥ {N(c.MinConfidence)} et risque de blessure non élevé.");
            case PlayerProfile.RisingProspect:
            case PlayerProfile.ReliableStarter:
                return (Recommendation.FollowClosely, "À suivre de près : profil prometteur ou titulaire fiable.");
            case PlayerProfile.RotationPlayer:
                return (Recommendation.Observe, "À observer : joueur de rotation.");
            default:
                return (Recommendation.Discard, "À écarter : profil limité.");
        }
    }

    private static readonly Dictionary<Position, (string Name, AttributeKey[] Attrs)[]> Styles = new()
    {
        [Position.Striker] = new[] {
            ("Renard des surfaces", new[] { AttributeKey.Finishing, AttributeKey.Composure, AttributeKey.Decisions }),
            ("Pivot puissant", new[] { AttributeKey.Strength, AttributeKey.Jumping, AttributeKey.BallControl }),
            ("Attaquant mobile", new[] { AttributeKey.Pace, AttributeKey.Dribbling, AttributeKey.Agility }) },
        [Position.Winger] = new[] {
            ("Ailier percutant", new[] { AttributeKey.Pace, AttributeKey.Dribbling }),
            ("Ailier centreur", new[] { AttributeKey.Crossing, AttributeKey.Stamina, AttributeKey.Vision }),
            ("Ailier buteur", new[] { AttributeKey.Finishing, AttributeKey.Composure }) },
        [Position.AttackingMid] = new[] {
            ("Meneur de jeu", new[] { AttributeKey.Vision, AttributeKey.Passing }),
            ("Soutien buteur", new[] { AttributeKey.Finishing, AttributeKey.Dribbling }),
            ("Créateur technique", new[] { AttributeKey.BallControl, AttributeKey.Dribbling, AttributeKey.Agility }) },
        [Position.CentralMid] = new[] {
            ("Box-to-box", new[] { AttributeKey.Stamina, AttributeKey.WorkRate }),
            ("Régisseur", new[] { AttributeKey.Passing, AttributeKey.Vision, AttributeKey.Decisions }),
            ("Récupérateur", new[] { AttributeKey.Tackling, AttributeKey.Interception }) },
        [Position.DefensiveMid] = new[] {
            ("Sentinelle", new[] { AttributeKey.Interception, AttributeKey.Marking, AttributeKey.Decisions }),
            ("Briseur", new[] { AttributeKey.Tackling, AttributeKey.Strength }),
            ("Relayeur", new[] { AttributeKey.Passing, AttributeKey.Vision }) },
        [Position.FullBack] = new[] {
            ("Latéral offensif", new[] { AttributeKey.Crossing, AttributeKey.Pace, AttributeKey.Dribbling }),
            ("Latéral défensif", new[] { AttributeKey.Tackling, AttributeKey.Marking }),
            ("Latéral polyvalent", new[] { AttributeKey.Stamina, AttributeKey.WorkRate }) },
        [Position.CentreBack] = new[] {
            ("Stoppeur", new[] { AttributeKey.Tackling, AttributeKey.Strength, AttributeKey.Jumping }),
            ("Relanceur", new[] { AttributeKey.Passing, AttributeKey.Composure, AttributeKey.Vision }),
            ("Anticipateur", new[] { AttributeKey.Interception, AttributeKey.Marking, AttributeKey.Pace }) },
        [Position.Goalkeeper] = new[] {
            ("Gardien de ligne", new[] { AttributeKey.Reflexes, AttributeKey.Agility }),
            ("Gardien dominant", new[] { AttributeKey.Handling, AttributeKey.AerialCommand }),
            ("Gardien relanceur", new[] { AttributeKey.Distribution, AttributeKey.Decisions }) },
    };

    // Style retenu : celui dont la moyenne des attributs est la plus elevee
    public static string Archetype(Position position, IReadOnlyDictionary<AttributeKey, double> values)
    {
        string best = "Non déterminé";
        double bestScore = double.MinValue;
        foreach (var (name, attrs) in Styles[position])
        {
            var present = attrs.Where(values.ContainsKey).Select(a => values[a]).ToList();
            if (present.Count == 0) continue;
            double avg = present.Average();
            if (avg > bestScore) { bestScore = avg; best = name; }
        }
        return best;
    }
}
