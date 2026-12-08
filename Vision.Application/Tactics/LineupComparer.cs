using Vision.Domain.Enums;

namespace Vision.Application.Tactics;

// Comparaison de deux compositions : scores moyens par ligne et global
public static class LineupComparer
{
    private enum Line { Defense, Midfield, Attack }

    public static LineupComparison Compare(IReadOnlyList<LineupSlotScore> first,
        IReadOnlyList<LineupSlotScore> second) =>
        new(Scores(first), Scores(second));

    public static LineupLineScores Scores(IReadOnlyList<LineupSlotScore> slots)
    {
        double Average(IEnumerable<LineupSlotScore> source)
        {
            var list = source.ToList();
            return list.Count == 0 ? 0 : list.Average(s => s.TalentScore);
        }

        return new LineupLineScores(
            Average(slots.Where(s => LineOf(s.Position) == Line.Defense)),
            Average(slots.Where(s => LineOf(s.Position) == Line.Midfield)),
            Average(slots.Where(s => LineOf(s.Position) == Line.Attack)),
            Average(slots));
    }

    private static Line LineOf(Position position) => position switch
    {
        Position.Goalkeeper or Position.CentreBack or Position.FullBack => Line.Defense,
        Position.Winger or Position.Striker => Line.Attack,
        _ => Line.Midfield
    };
}
