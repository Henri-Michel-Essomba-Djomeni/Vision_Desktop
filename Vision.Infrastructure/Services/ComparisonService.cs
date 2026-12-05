using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Domain.Enums;

namespace Vision.Infrastructure.Services;

// Compare jusqu'a trois joueurs sur un meme jeu de huit axes
public class ComparisonService : IComparisonService
{
    private readonly IPlayerService _players;
    public ComparisonService(IPlayerService players) => _players = players;

    public async Task<ComparisonResult> CompareAsync(IReadOnlyList<Guid> playerIds)
    {
        var requested = playerIds.Where(id => id != Guid.Empty).ToList();
        // Refus explicite d'un meme joueur selectionne deux fois
        if (requested.Count != requested.Distinct().Count())
            throw new ArgumentException("Un même joueur ne peut pas être comparé deux fois.", nameof(playerIds));

        var ids = requested.Take(3).ToList();
        var data = new List<PlayerProfileData>();
        foreach (var id in ids)
        {
            var profile = await _players.GetProfileAsync(id);
            if (profile != null) data.Add(profile);
        }
        if (data.Count == 0) return new ComparisonResult();

        // Les radars doivent etre superposes sur les memes axes
        var axesPosition = data[0].Player.PrimaryPosition == Position.Goalkeeper
            ? Position.Goalkeeper : Position.Striker;
        var axes = RadarProfile.Axes(axesPosition);

        var players = data.Select(d =>
        {
            var stats = d.Player.MatchStats;
            var minutes = stats.Sum(m => m.MinutesPlayed);
            return new ComparisonPlayer
            {
                PlayerId = d.Player.Id,
                FullName = d.Player.FullName,
                Position = d.Player.PrimaryPosition,
                Age = d.Player.Age(DateTime.Today),
                Score = d.Score,
                AxisValues = RadarProfile.Values(d.Attributes, axesPosition),
                GoalsPer90 = ComparisonRules.Per90(stats.Sum(m => m.Goals), minutes),
                AssistsPer90 = ComparisonRules.Per90(stats.Sum(m => m.Assists), minutes)
            };
        }).ToList();

        var series = players.Select(p => p.AxisValues).ToList();
        return new ComparisonResult
        {
            Axes = axes,
            Players = players,
            AttributesWon = ComparisonRules.AttributesWon(series),
            BiggestEdges = ComparisonRules.BiggestEdges(axes, series, players.Select(p => p.FullName).ToList())
        };
    }
}
