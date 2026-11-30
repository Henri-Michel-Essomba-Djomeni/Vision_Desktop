using A = Vision.Domain.Enums.AttributeKey;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

public static class DefaultScoringConfig
{
    public static ScoringConfig Create()
    {
        var c = new ScoringConfig();
        c.Weights[Position.Striker] = W((A.Finishing, 5), (A.Pace, 3), (A.Composure, 3), (A.BallControl, 2), (A.Dribbling, 2),
            (A.Decisions, 2), (A.Strength, 2), (A.Jumping, 1), (A.WorkRate, 1), (A.Agility, 1));
        c.Weights[Position.Winger] = W((A.Pace, 5), (A.Dribbling, 5), (A.Crossing, 3), (A.Agility, 3), (A.Finishing, 2),
            (A.BallControl, 2), (A.Stamina, 2), (A.Vision, 1), (A.Decisions, 1));
        c.Weights[Position.AttackingMid] = W((A.Vision, 5), (A.Passing, 5), (A.BallControl, 3), (A.Dribbling, 3), (A.Decisions, 3),
            (A.Finishing, 2), (A.Composure, 2), (A.Agility, 1));
        c.Weights[Position.CentralMid] = W((A.Passing, 4), (A.Stamina, 4), (A.Vision, 3), (A.WorkRate, 3), (A.Decisions, 3),
            (A.BallControl, 3), (A.Tackling, 2), (A.Interception, 2), (A.Strength, 1));
        c.Weights[Position.DefensiveMid] = W((A.Tackling, 5), (A.Interception, 4), (A.Marking, 3), (A.Stamina, 3), (A.Passing, 3),
            (A.Strength, 3), (A.WorkRate, 3), (A.Decisions, 2), (A.Leadership, 1));
        c.Weights[Position.FullBack] = W((A.Pace, 4), (A.Stamina, 4), (A.Crossing, 3), (A.Tackling, 3), (A.WorkRate, 3),
            (A.Marking, 2), (A.Dribbling, 2), (A.Agility, 2), (A.Passing, 2));
        c.Weights[Position.CentreBack] = W((A.Marking, 5), (A.Tackling, 5), (A.Interception, 4), (A.Strength, 4), (A.Jumping, 4),
            (A.Composure, 2), (A.Decisions, 2), (A.Leadership, 2), (A.Pace, 2), (A.Passing, 1));
        c.Weights[Position.Goalkeeper] = W((A.Reflexes, 6), (A.Handling, 5), (A.AerialCommand, 4), (A.Distribution, 3),
            (A.Composure, 2), (A.Decisions, 2), (A.Agility, 2), (A.Leadership, 1));
        return c;
    }

    private static Dictionary<AttributeKey, double> W(params (AttributeKey, double)[] items) =>
        items.ToDictionary(i => i.Item1, i => i.Item2);
}
