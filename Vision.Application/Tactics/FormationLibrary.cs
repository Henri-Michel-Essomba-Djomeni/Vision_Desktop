using Vision.Domain.Enums;

namespace Vision.Application.Tactics;

// Poste d'une formation : coordonnees normalisees, gardien en bas (X/Y entre 0 et 1)
public sealed record FormationSlot(int Index, Position Position, double X, double Y);

public sealed record Formation(
    FormationCode Code,
    string Label,
    IReadOnlyList<FormationSlot> Starters,
    IReadOnlyList<Position> BenchPositions);

// Bibliotheque des formations : 11 postes chacune plus 7 places de remplacants
public static class FormationLibrary
{
    public static IReadOnlyList<Formation> All { get; } =
    [
        Build(FormationCode.Four333, "4-3-3",
            [S(0, Position.Goalkeeper, .50, .05), S(1, Position.FullBack, .15, .22),
             S(2, Position.CentreBack, .38, .20), S(3, Position.CentreBack, .62, .20), S(4, Position.FullBack, .85, .22),
             S(5, Position.DefensiveMid, .50, .38),
             S(6, Position.CentralMid, .30, .55), S(7, Position.CentralMid, .70, .55),
             S(8, Position.Winger, .12, .78), S(9, Position.Winger, .88, .78),
             S(10, Position.Striker, .50, .88)]),
        Build(FormationCode.Four442, "4-4-2",
            [S(0, Position.Goalkeeper, .50, .05), S(1, Position.FullBack, .15, .22),
             S(2, Position.CentreBack, .38, .20), S(3, Position.CentreBack, .62, .20), S(4, Position.FullBack, .85, .22),
             S(5, Position.Winger, .12, .52), S(6, Position.CentralMid, .38, .55),
             S(7, Position.CentralMid, .62, .55), S(8, Position.Winger, .88, .52),
             S(9, Position.Striker, .38, .85), S(10, Position.Striker, .62, .85)]),
        Build(FormationCode.Four231, "4-2-3-1",
            [S(0, Position.Goalkeeper, .50, .05), S(1, Position.FullBack, .15, .22),
             S(2, Position.CentreBack, .38, .20), S(3, Position.CentreBack, .62, .20), S(4, Position.FullBack, .85, .22),
             S(5, Position.DefensiveMid, .38, .40), S(6, Position.DefensiveMid, .62, .40),
             S(7, Position.Winger, .15, .68), S(8, Position.AttackingMid, .50, .62), S(9, Position.Winger, .85, .68),
             S(10, Position.Striker, .50, .88)]),
        Build(FormationCode.Three532, "3-5-2",
            [S(0, Position.Goalkeeper, .50, .05),
             S(1, Position.CentreBack, .28, .20), S(2, Position.CentreBack, .50, .22), S(3, Position.CentreBack, .72, .20),
             S(4, Position.FullBack, .10, .48), S(5, Position.FullBack, .90, .48),
             S(6, Position.DefensiveMid, .50, .42),
             S(7, Position.CentralMid, .32, .60), S(8, Position.CentralMid, .68, .60),
             S(9, Position.Striker, .38, .85), S(10, Position.Striker, .62, .85)]),
        Build(FormationCode.Five323, "5-3-2",
            [S(0, Position.Goalkeeper, .50, .05),
             S(1, Position.FullBack, .12, .24), S(2, Position.CentreBack, .32, .20),
             S(3, Position.CentreBack, .50, .22), S(4, Position.CentreBack, .68, .20), S(5, Position.FullBack, .88, .24),
             S(6, Position.CentralMid, .28, .58), S(7, Position.DefensiveMid, .50, .48), S(8, Position.CentralMid, .72, .58),
             S(9, Position.Striker, .38, .85), S(10, Position.Striker, .62, .85)]),
        Build(FormationCode.Four151, "4-1-4-1",
            [S(0, Position.Goalkeeper, .50, .05), S(1, Position.FullBack, .15, .22),
             S(2, Position.CentreBack, .38, .20), S(3, Position.CentreBack, .62, .20), S(4, Position.FullBack, .85, .22),
             S(5, Position.DefensiveMid, .50, .35),
             S(6, Position.Winger, .12, .62), S(7, Position.CentralMid, .38, .60),
             S(8, Position.AttackingMid, .62, .60), S(9, Position.Winger, .88, .62),
             S(10, Position.Striker, .50, .85)])
    ];

    public static Formation Get(FormationCode code) =>
        All.First(f => f.Code == code);

    private static FormationSlot S(int index, Position position, double x, double y) =>
        new(index, position, x, y);

    private static Formation Build(FormationCode code, string label, FormationSlot[] starters) => new(
        code,
        label,
        starters,
        [Position.Goalkeeper, Position.CentreBack, Position.FullBack, Position.DefensiveMid,
         Position.CentralMid, Position.Winger, Position.Striker]);
}
