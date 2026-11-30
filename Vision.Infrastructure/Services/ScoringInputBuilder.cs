using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Infrastructure.Services;

// Transforme les entites en entrees du moteur de scoring (a une date donnee)
public static class ScoringInputBuilder
{
    public static PlayerScoringInput Build(Player p, DateTime asOf, IReadOnlyDictionary<AttributeKey, double>? peers = null) => new()
    {
        AsOf = asOf,
        Age = p.Age(asOf),
        Position = p.PrimaryPosition,
        Evaluations = p.Evaluations.Where(e => e.Date <= asOf).Select(e => new EvaluationSnapshot
        {
            Date = e.Date,
            Values = e.Scores.ToDictionary(s => s.Attribute, s => s.Value)
        }).ToList(),
        Matches = p.MatchStats.Where(m => m.Date <= asOf).Select(m => new MatchSnapshot
        {
            Date = m.Date, MinutesPlayed = m.MinutesPlayed, Goals = m.Goals, Assists = m.Assists, Shots = m.Shots,
            ShotsOnTarget = m.ShotsOnTarget, KeyPasses = m.KeyPasses, PassesAttempted = m.PassesAttempted,
            PassesCompleted = m.PassesCompleted, DribblesAttempted = m.DribblesAttempted, DribblesWon = m.DribblesWon,
            TacklesWon = m.TacklesWon, Interceptions = m.Interceptions, Saves = m.Saves, GoalsConceded = m.GoalsConceded,
            YellowCards = m.YellowCards, RedCards = m.RedCards, Rating = m.Rating
        }).ToList(),
        Injuries = p.Injuries.Where(i => i.StartDate <= asOf).Select(i => ToSnapshot(i, asOf)).ToList(),
        PeerAverages = peers == null ? null : new Dictionary<AttributeKey, double>(peers)
    };

    private static InjurySnapshot ToSnapshot(Injury i, DateTime asOf)
    {
        bool recovered = i.ActualReturn.HasValue && i.ActualReturn.Value <= asOf;
        var end = recovered ? i.ActualReturn!.Value : asOf;
        return new InjurySnapshot
        {
            BodyPart = i.BodyPart, Severity = i.Severity, StartDate = i.StartDate,
            DaysLost = Math.Max(0, (int)(end - i.StartDate).TotalDays), IsActive = !recovered
        };
    }

    // Moyenne de chaque attribut par poste, calculee sur toute la base
    public static Dictionary<Position, Dictionary<AttributeKey, double>> PeerAverages(IEnumerable<Player> players, DateTime asOf)
    {
        var result = new Dictionary<Position, Dictionary<AttributeKey, double>>();
        foreach (var group in players.GroupBy(p => p.PrimaryPosition))
        {
            var profiles = group.Select(p => CurrentAbilityCalculator.AttributeProfile(Build(p, asOf).Evaluations)).ToList();
            var avg = new Dictionary<AttributeKey, double>();
            foreach (var attr in Enum.GetValues<AttributeKey>())
            {
                var values = profiles.Where(pr => pr.ContainsKey(attr)).Select(pr => pr[attr]).ToList();
                if (values.Count > 0) avg[attr] = values.Average();
            }
            result[group.Key] = avg;
        }
        return result;
    }

    public static List<(Player Player, ScoreResult Score)> ScoreAll(IEnumerable<Player> players, IScoringEngine engine,
        ScoringConfig config, DateTime asOf)
    {
        var list = players.ToList();
        var peers = PeerAverages(list, asOf);
        return list.Select(p => (p, engine.Compute(Build(p, asOf, peers.GetValueOrDefault(p.PrimaryPosition)), config))).ToList();
    }
}
