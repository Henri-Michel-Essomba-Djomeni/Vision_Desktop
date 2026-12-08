using FluentAssertions;
using Vision.Application.Tactics;
using Vision.Domain.Enums;
using Xunit;

namespace Vision.Tests;

// Editeur de composition pur (utilise par l'ecran Tactique) : placer,
// echanger, retirer, capitanat unique, application de la proposition
public sealed class TacticsEditorTests
{
    private static List<EditorSlot> Slots() =>
        FormationLibrary.Get(FormationCode.Four333).Starters
            .Select(s => new EditorSlot(s.Index, s.Position, null, false, true))
            .Concat(FormationLibrary.Get(FormationCode.Four333).BenchPositions
                .Select((p, i) => new EditorSlot(11 + i, p, null, false, false)))
            .ToList();

    private static Guid Id(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    [Fact]
    public void Place_OnEmptySlot_ThenSwap_WhenPlayerAlreadyPlaced()
    {
        var p1 = Id(1);
        var p2 = Id(2);
        var slots = Slots();

        slots = LineupEditor.Place(slots, 0, p1).ToList();
        slots.Single(s => s.SlotIndex == 0).PlayerId.Should().Be(p1);

        slots = LineupEditor.Place(slots, 10, p2).ToList();
        slots = LineupEditor.SetCaptain(slots, 10).ToList();

        // Deplacer p2 (capitaine) sur le poste du gardien : echange
        slots = LineupEditor.Place(slots, 0, p2).ToList();
        slots.Single(s => s.SlotIndex == 0).PlayerId.Should().Be(p2);
        slots.Single(s => s.SlotIndex == 0).IsCaptain.Should().BeTrue("le capitanat suit le joueur");
        slots.Single(s => s.SlotIndex == 10).PlayerId.Should().Be(p1);
        slots.Single(s => s.SlotIndex == 10).IsCaptain.Should().BeFalse();
        LineupEditor.HasDuplicate(slots).Should().BeFalse();
    }

    [Fact]
    public void Place_OnOccupiedSlot_FromPanel_DisplacesPreviousPlayer()
    {
        var p1 = Id(1);
        var p2 = Id(2);
        var slots = LineupEditor.Place(Slots(), 5, p1).ToList();
        slots = LineupEditor.Place(slots, 5, p2).ToList();

        slots.Single(s => s.SlotIndex == 5).PlayerId.Should().Be(p2);
        slots.Should().NotContain(s => s.PlayerId == p1);
        LineupEditor.HasDuplicate(slots).Should().BeFalse();
    }

    [Fact]
    public void Remove_ClearsPlayerAndCaptain_AndSetCaptainIsUnique()
    {
        var p1 = Id(1);
        var p2 = Id(2);
        var slots = LineupEditor.Place(Slots(), 0, p1).ToList();
        slots = LineupEditor.Place(slots, 10, p2).ToList();
        slots = LineupEditor.SetCaptain(slots, 0).ToList();
        slots = LineupEditor.SetCaptain(slots, 10).ToList();
        slots.Count(s => s.IsCaptain).Should().Be(1);

        // Capitanat sur un poste vide : sans effet
        var before = slots.ToList();
        LineupEditor.SetCaptain(slots, 3).Should().Equal(before);

        slots = LineupEditor.Remove(slots, 10).ToList();
        var removed = slots.Single(s => s.SlotIndex == 10);
        removed.PlayerId.Should().BeNull();
        removed.IsCaptain.Should().BeFalse();
    }

    [Fact]
    public void ApplySuggestion_FillsStartersBenchAndCaptain()
    {
        var players = Enumerable.Range(1, 18).Select(i => new SuggestPlayerInput(
            Id(i),
            i % 8 == 0 ? Position.Goalkeeper : (Position)(i % 8),
            null,
            50 + i,
            AvailabilityStatus.Available,
            new Dictionary<AttributeKey, double> { [AttributeKey.Leadership] = i })).ToList();
        var suggestion = LineupSuggester.Suggest(FormationLibrary.Get(FormationCode.Four333), players);

        var applied = LineupEditor.ApplySuggestion(Slots(), suggestion);

        applied.Where(s => s.IsStarter).Count(s => s.PlayerId.HasValue)
            .Should().Be(suggestion.Starters.Count(s => s.PlayerId.HasValue));
        applied.Count(s => s.IsCaptain).Should().Be(1);
        applied.Single(s => s.IsCaptain).PlayerId.Should().Be(suggestion.CaptainPlayerId);
        applied.Where(s => !s.IsStarter).Count(s => s.PlayerId.HasValue)
            .Should().Be(Math.Min(7, suggestion.Bench.Count));
        LineupEditor.HasDuplicate(applied).Should().BeFalse();
    }
}
