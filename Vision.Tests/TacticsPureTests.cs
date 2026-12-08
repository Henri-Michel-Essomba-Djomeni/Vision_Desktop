using FluentAssertions;
using Vision.Application.Tactics;
using Vision.Domain.Enums;

namespace Vision.Tests;

// Moteur tactique pur : formations, disponibilites, proposition optimale
// deterministe, validation et comparaison de compositions
public sealed class TacticsPureTests
{
    [Fact]
    public void FormationLibrary_EachFormationHas11SlotsOneKeeperValidCoordinates()
    {
        FormationLibrary.All.Should().HaveCount(6);
        foreach (var formation in FormationLibrary.All)
        {
            formation.Starters.Should().HaveCount(11, formation.Label);
            formation.Starters.Count(s => s.Position == Position.Goalkeeper).Should().Be(1, formation.Label);
            formation.Starters.Should().AllSatisfy(s =>
            {
                s.X.Should().BeInRange(0, 1);
                s.Y.Should().BeInRange(0, 1);
            });
            formation.BenchPositions.Should().HaveCount(7, formation.Label);
        }
    }

    [Fact]
    public void Availability_InjuryHighRiskLoadAndClean()
    {
        AvailabilityCalculator.Calculate(new PlayerAvailabilityInput(true, 10, 0))
            .Status.Should().Be(AvailabilityStatus.Unavailable);
        AvailabilityCalculator.Calculate(new PlayerAvailabilityInput(true, 10, 0))
            .Reason.Should().Contain("Blessure");

        var risk = AvailabilityCalculator.Calculate(new PlayerAvailabilityInput(false, 80, 0));
        risk.Status.Should().Be(AvailabilityStatus.Reserve);
        risk.Reason.Should().Contain("Risque de blessure élevé");

        var load = AvailabilityCalculator.Calculate(new PlayerAvailabilityInput(false, 10, 300));
        load.Status.Should().Be(AvailabilityStatus.Reserve);
        load.Reason.Should().Contain("Charge élevée");

        AvailabilityCalculator.Calculate(new PlayerAvailabilityInput(false, 10, 270))
            .Status.Should().Be(AvailabilityStatus.Available, "270 minutes exactement restent disponibles");

        AvailabilityCalculator.Calculate(new PlayerAvailabilityInput(false, 10, 90))
            .Status.Should().Be(AvailabilityStatus.Available);
    }

    private static SuggestPlayerInput Player(Position position, double talent,
        AvailabilityStatus availability = AvailabilityStatus.Available,
        Position? secondary = null, double leadership = 50) => new(
        Guid.NewGuid(), position, secondary, talent, availability,
        new Dictionary<AttributeKey, double> { [AttributeKey.Leadership] = leadership });

    private static List<SuggestPlayerInput> FullSquad()
    {
        var captain = Player(Position.CentreBack, 85, leadership: 95);
        return
        [
            Player(Position.Goalkeeper, 80),
            Player(Position.Goalkeeper, 70, AvailabilityStatus.Reserve, leadership: 90),
            Player(Position.CentreBack, 99, AvailabilityStatus.Unavailable), // jamais aligne
            captain,
            Player(Position.CentreBack, 80),
            Player(Position.FullBack, 83),
            Player(Position.FullBack, 79),
            Player(Position.FullBack, 72),
            Player(Position.DefensiveMid, 84),
            Player(Position.CentralMid, 88),
            Player(Position.CentralMid, 82),
            Player(Position.CentralMid, 78),
            Player(Position.Winger, 90),
            Player(Position.Winger, 83),
            Player(Position.Winger, 77),
            Player(Position.Striker, 91),
            Player(Position.Striker, 85)
        ];
    }

    [Fact]
    public void Suggester_FillsEleven_NoDuplicates_NoUnavailable_OneKeeper_Deterministic()
    {
        var formation = FormationLibrary.Get(FormationCode.Four333);
        var players = FullSquad();
        var unavailable = players.Where(p => p.Availability == AvailabilityStatus.Unavailable)
            .Select(p => p.Id).ToList();

        var first = LineupSuggester.Suggest(formation, players);
        var second = LineupSuggester.Suggest(formation, players.AsEnumerable().Reverse().ToList());

        first.Starters.Should().HaveCount(11);
        first.Starters.Should().AllSatisfy(s => s.PlayerId.Should().NotBeNull());
        var ids = first.Starters.Select(s => s.PlayerId!.Value).ToList();
        ids.Should().OnlyHaveUniqueItems();
        ids.Intersect(unavailable).Should().BeEmpty();
        first.Starters.Count(s => s.Position == Position.Goalkeeper).Should().Be(1);

        // Determinisme : meme resultat, entree inverse comprise
        second.Starters.Select(s => s.PlayerId).Should().Equal(first.Starters.Select(s => s.PlayerId));
        second.CaptainPlayerId.Should().Be(first.CaptainPlayerId);
        first.CaptainPlayerId.Should().Be(players.Single(p => p.Attributes[AttributeKey.Leadership] == 95).Id);

        // Le gardien de reserve complete le banc
        first.Bench.Select(b => b.PlayerId).Should().Contain(
            players.First(p => p.Position == Position.Goalkeeper && p.Availability == AvailabilityStatus.Reserve).Id);
    }

    [Fact]
    public void Suggester_SecondaryPositionPenalty_AndMissingPlayers()
    {
        var formation = FormationLibrary.Get(FormationCode.Four333);
        var fillers = new List<SuggestPlayerInput>
        {
            Player(Position.Goalkeeper, 80),
            Player(Position.CentreBack, 85), Player(Position.CentreBack, 84),
            Player(Position.FullBack, 83), Player(Position.FullBack, 82),
            Player(Position.DefensiveMid, 84),
            Player(Position.CentralMid, 88), Player(Position.CentralMid, 86),
            Player(Position.Striker, 90)
        };
        var secondary = Player(Position.AttackingMid, 88, secondary: Position.Winger);
        var suggestion = LineupSuggester.Suggest(formation, fillers.Append(secondary).ToList());

        var wingerSlots = suggestion.Starters.Where(s => s.Position == Position.Winger).ToList();
        wingerSlots.Should().ContainSingle(s => s.PlayerId == secondary.Id);
        wingerSlots.Single(s => s.PlayerId == secondary.Id)
            .Justification.Should().Contain("poste secondaire (malus de 8 points)");
        wingerSlots.Should().ContainSingle(s => s.PlayerId == null);
    }

    [Fact]
    public void Suggester_ExchangeImprovementBeatsNaiveGreedy()
    {
        var formation = FormationLibrary.Get(FormationCode.Four333);
        var fillers = new List<SuggestPlayerInput>
        {
            Player(Position.Goalkeeper, 80),
            Player(Position.CentreBack, 85), Player(Position.CentreBack, 84),
            Player(Position.FullBack, 83), Player(Position.FullBack, 82),
            Player(Position.Winger, 90), Player(Position.Winger, 89),
            Player(Position.Striker, 91)
        };
        // A : milieu central 95, secondaire defensif (malus 8 -> 89 au poste defensif)
        var a = Player(Position.CentralMid, 95, secondary: Position.DefensiveMid);
        var b = Player(Position.DefensiveMid, 88);
        var c = Player(Position.CentralMid, 86);
        var d = Player(Position.CentralMid, 60);
        var suggestion = LineupSuggester.Suggest(formation,
            fillers.Concat([a, b, c, d]).ToList());

        var dm = suggestion.Starters.Single(s => s.Position == Position.DefensiveMid);
        dm.PlayerId.Should().Be(b.Id, "B titulaire au poste defensif plutot que A malusé");
        var cmPlayers = suggestion.Starters.Where(s => s.Position == Position.CentralMid)
            .Select(s => s.PlayerId).ToList();
        cmPlayers.Should().Contain(a.Id);
        cmPlayers.Should().Contain(c.Id);
    }

    [Fact]
    public void Suggester_NoCandidate_LeavesSlotsEmptyWithReason()
    {
        var suggestion = LineupSuggester.Suggest(FormationLibrary.Get(FormationCode.Four442), []);
        suggestion.Starters.Should().HaveCount(11);
        suggestion.Starters.Should().AllSatisfy(s =>
        {
            s.PlayerId.Should().BeNull();
            s.Justification.Should().Contain("Aucun joueur disponible");
        });
        suggestion.CaptainPlayerId.Should().BeNull();
    }

    [Fact]
    public void Validator_ElevenKeeperDuplicatesCaptain_UnavailableIsWarningOnly()
    {
        var keeper = Guid.NewGuid();
        var captain = Guid.NewGuid();
        var ids = Enumerable.Range(0, 9).Select(_ => Guid.NewGuid()).ToList();
        var starters = new List<SlotAssignment>
        {
            new(0, Position.Goalkeeper, keeper, false),
            new(1, Position.CentreBack, captain, true)
        };
        starters.AddRange(ids.Select((id, i) => new SlotAssignment(i + 2, Position.CentralMid, id, false)));
        var availability = starters.Where(s => s.PlayerId.HasValue)
            .ToDictionary(s => s.PlayerId!.Value, _ => AvailabilityStatus.Available);

        var ok = LineupValidator.Validate(starters, availability);
        ok.IsValid.Should().BeTrue();
        ok.Errors.Should().BeEmpty();

        var tenOnly = LineupValidator.Validate(starters.Take(10).ToList(), availability);
        tenOnly.IsValid.Should().BeFalse();
        tenOnly.Errors.Should().Contain(e => e.Contains("11 titulaires"));

        var twoKeepers = starters
            .Select((s, i) => i == 3 ? s with { Position = Position.Goalkeeper } : s)
            .ToList();
        LineupValidator.Validate(twoKeepers, availability).Errors
            .Should().Contain(e => e.Contains("gardien"));

        var duplicated = starters
            .Select((s, i) => i == 5 ? s with { PlayerId = keeper } : s)
            .ToList();
        LineupValidator.Validate(duplicated, availability).Errors
            .Should().Contain(e => e.Contains("double"));

        var noCaptain = starters.Select(s => s with { IsCaptain = false }).ToList();
        LineupValidator.Validate(noCaptain, availability).Errors
            .Should().Contain(e => e.Contains("capitaine"));

        var unavailable = new Dictionary<Guid, AvailabilityStatus>(availability)
        {
            [captain] = AvailabilityStatus.Unavailable
        };
        var warned = LineupValidator.Validate(starters, unavailable);
        warned.IsValid.Should().BeTrue("un indisponible aligne n'est qu'un avertissement");
        warned.Warnings.Should().ContainSingle().Which.Should().Contain(captain.ToString());
    }

    [Fact]
    public void Comparer_AveragesByLine()
    {
        var a = new List<LineupSlotScore>
        {
            new(Position.Goalkeeper, 80), new(Position.CentreBack, 70), new(Position.CentreBack, 90),
            new(Position.FullBack, 60), new(Position.DefensiveMid, 80), new(Position.CentralMid, 70),
            new(Position.Winger, 90), new(Position.Striker, 100)
        };
        var b = new List<LineupSlotScore> { new(Position.Goalkeeper, 60), new(Position.Striker, 50) };

        var comparison = LineupComparer.Compare(a, b);

        comparison.First.Defense.Should().BeApproximately(75, 0.001);
        comparison.First.Midfield.Should().BeApproximately(75, 0.001);
        comparison.First.Attack.Should().BeApproximately(95, 0.001);
        comparison.First.Overall.Should().BeApproximately(80, 0.001);
        comparison.Second.Defense.Should().BeApproximately(60, 0.001);
        comparison.Second.Midfield.Should().BeApproximately(0, 0.001);
        comparison.Second.Attack.Should().BeApproximately(50, 0.001);
    }
}
