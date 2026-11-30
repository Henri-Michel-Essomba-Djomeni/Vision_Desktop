using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Les 8 axes communs du radar (fiche joueur et comparateur)
public static class RadarProfile
{
    private static readonly AttributeKey[] GoalkeeperAxes =
    {
        AttributeKey.Reflexes, AttributeKey.Handling, AttributeKey.AerialCommand, AttributeKey.Distribution,
        AttributeKey.Agility, AttributeKey.Composure, AttributeKey.Decisions, AttributeKey.Leadership
    };

    public static IReadOnlyList<string> Axes(Position position) => position == Position.Goalkeeper
        ? GoalkeeperAxes.Select(Labels.Attribute).ToList()
        : new List<string> { "Finition", "Passes", "Dribble", "Vision", "Vitesse", "Physique", "Aérien", "Défense" };

    public static IReadOnlyList<double> Values(IReadOnlyDictionary<AttributeKey, double> a, Position position)
    {
        double V(AttributeKey k) => a.TryGetValue(k, out var v) ? v : 0;
        double Avg(params AttributeKey[] ks) => ks.Average(V);
        if (position == Position.Goalkeeper) return GoalkeeperAxes.Select(V).ToList();
        return new List<double>
        {
            V(AttributeKey.Finishing), V(AttributeKey.Passing), V(AttributeKey.Dribbling), V(AttributeKey.Vision),
            V(AttributeKey.Pace), Avg(AttributeKey.Strength, AttributeKey.Stamina), V(AttributeKey.Jumping),
            Avg(AttributeKey.Tackling, AttributeKey.Marking, AttributeKey.Interception)
        };
    }
}
