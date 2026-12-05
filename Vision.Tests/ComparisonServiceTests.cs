using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Services;

namespace Vision.Tests;

// Tests du comparateur : 2 joueurs, 3 joueurs, doublon refuse
public class ComparisonServiceTests
{
    private static readonly Guid IdA = Guid.NewGuid();
    private static readonly Guid IdB = Guid.NewGuid();
    private static readonly Guid IdC = Guid.NewGuid();

    private static PlayerProfileData Profile(Guid id, string first, string last, Position position, double value)
    {
        var player = new Player
        {
            Id = id,
            FirstName = first,
            LastName = last,
            DateOfBirth = DateTime.Today.AddYears(-22),
            PrimaryPosition = position
        };
        return new PlayerProfileData
        {
            Player = player,
            Score = new ScoreResult
            {
                CurrentAbility = value,
                Potential = value,
                Performance = value,
                TalentScore = value,
                Confidence = 0.5,
                InjuryRisk = 10
            },
            Attributes = Enum.GetValues<AttributeKey>().ToDictionary(k => k, _ => value)
        };
    }

    private static ComparisonService Service()
    {
        var players = new Dictionary<Guid, PlayerProfileData>
        {
            [IdA] = Profile(IdA, "Albert", "Attaquant", Position.Striker, 70),
            [IdB] = Profile(IdB, "Boris", "Buteur", Position.Striker, 60),
            [IdC] = Profile(IdC, "Cyril", "Ailier", Position.Striker, 50)
        };
        return new ComparisonService(new FakePlayerService(players));
    }

    [Fact]
    public async Task Compare_deux_joueurs_renvoie_un_radar_superpose()
    {
        var result = await Service().CompareAsync(new[] { IdA, IdB });

        result.Players.Should().HaveCount(2);
        result.Axes.Should().HaveCount(8);
        result.AttributesWon.Should().Equal(8, 0);
        result.BiggestEdges.Should().HaveCount(3);
        result.Players.Select(p => p.FullName).Should().Equal("Albert Attaquant", "Boris Buteur");
    }

    [Fact]
    public async Task Compare_trois_joueurs_renvoie_trois_series()
    {
        var result = await Service().CompareAsync(new[] { IdA, IdB, IdC });

        result.Players.Should().HaveCount(3);
        result.AttributesWon.Should().Equal(8, 0, 0);
        result.Players.Select(p => p.AxisValues).Should().OnlyContain(v => v.Count == 8);
    }

    [Fact]
    public async Task Compare_refuse_un_joueur_en_double()
    {
        await FluentActions.Invoking(() => Service().CompareAsync(new[] { IdA, IdA }))
            .Should().ThrowAsync<ArgumentException>();
    }

    // Faux service joueurs : renvoie les profils demandes
    private sealed class FakePlayerService : IPlayerService
    {
        private readonly IReadOnlyDictionary<Guid, PlayerProfileData> _profiles;
        public FakePlayerService(IReadOnlyDictionary<Guid, PlayerProfileData> profiles) => _profiles = profiles;

        public Task<IReadOnlyList<PlayerListItem>> GetListAsync(PlayerFilter filter) =>
            Task.FromResult<IReadOnlyList<PlayerListItem>>(Array.Empty<PlayerListItem>());

        public Task<Player?> GetByIdAsync(Guid id) => Task.FromResult<Player?>(null);

        public Task<PlayerProfileData?> GetProfileAsync(Guid id) =>
            Task.FromResult(_profiles.TryGetValue(id, out var p) ? p : null);

        public Task<Player> CreateAsync(Player player) => Task.FromResult(player);
        public Task UpdateAsync(Player player) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id) => Task.CompletedTask;
        public Task<PlayerScoringInput> BuildScoringInputAsync(Guid playerId, DateTime asOf) =>
            Task.FromResult(new PlayerScoringInput());
        public Task<IReadOnlyList<Club>> GetClubsAsync() =>
            Task.FromResult<IReadOnlyList<Club>>(Array.Empty<Club>());
    }
}
