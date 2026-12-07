using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Promotion;
using Xunit;

namespace Vision.Tests;

// Garde de consentement, legende deterministe sans donnee sensible, meilleurs moments
public sealed class PromotionPureTests
{
    private static PromotionGuard.Input Valid() => new(
        HasClip: true, ConsentConfirmed: true, IsMinor: false, ConsentNote: null, PublicationAuthorized: true);

    [Fact]
    public void Guard_RejectsWithoutConsent()
    {
        var act = () => PromotionGuard.Ensure(Valid() with { ConsentConfirmed = false });
        act.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("consentement");
    }

    [Fact]
    public void Guard_RejectsMinorWithoutConsentNote()
    {
        var act = () => PromotionGuard.Ensure(Valid() with { IsMinor = true, ConsentNote = " " });
        act.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("mineur");
    }

    [Fact]
    public void Guard_RejectsWhenPublicationNotAuthorized()
    {
        var act = () => PromotionGuard.Ensure(Valid() with { PublicationAuthorized = false });
        act.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("autorisation de publier");
    }

    [Fact]
    public void Guard_RejectsWithoutClip_AndAcceptsValidCase()
    {
        var noClip = () => PromotionGuard.Ensure(Valid() with { HasClip = false });
        noClip.Should().Throw<InvalidOperationException>();

        var valid = () => PromotionGuard.Ensure(Valid() with { IsMinor = true, ConsentNote = "Tuteur légal" });
        valid.Should().NotThrow();
    }

    private static PromotionPlayerData SampleData() => new(
        FirstName: "Lina",
        LastName: "Dupont",
        PositionLabel: "Ailier",
        AgeYears: 19,
        ClubName: "Lyon",
        TopStrengths: [("Vitesse", 88), ("Dribble", 85), ("Centres", 70)],
        StyleLabel: "Ailière percutante");

    [Fact]
    public void Caption_ContainsPublishableData_AndHashtags()
    {
        var caption = PromotionContentBuilder.CaptionWithHashtags(SampleData());

        caption.Should().Contain("Lina Dupont").And.Contain("Ailier").And.Contain("19 ans")
            .And.Contain("Lyon").And.Contain("Vitesse 88").And.Contain("Ailière percutante");
        caption.Should().Contain("#Football").And.Contain("#Talent").And.Contain("#Vision").And.Contain("#Ailier");
    }

    [Fact]
    public void Caption_NeverContainsForbiddenWords()
    {
        var caption = PromotionContentBuilder.CaptionWithHashtags(SampleData()).ToLowerInvariant();

        foreach (var forbidden in new[]
                 {
                     "contrat", "salaire", "blessure", "adresse", "téléphone", "telephone",
                     "naissance", "€", "risque", "médecin", "medecin"
                 })
        {
            caption.Should().NotContain(forbidden, $"le mot interdit « {forbidden} » ne doit jamais sortir");
        }
    }

    [Fact]
    public void BestMoments_FlaggedFirst_ThenPositives_ThenRecent()
    {
        var older = new DateTime(2026, 1, 1);
        var newer = new DateTime(2026, 6, 1);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();

        var selected = BestMomentSelector.Select(
        [
            new BestMomentCandidate(a, IsBestMoment: false, PositiveMarkers: 9, RecordedAt: newer),
            new BestMomentCandidate(b, IsBestMoment: true, PositiveMarkers: 0, RecordedAt: older),
            new BestMomentCandidate(c, IsBestMoment: false, PositiveMarkers: 9, RecordedAt: older),
            new BestMomentCandidate(d, IsBestMoment: false, PositiveMarkers: 2, RecordedAt: newer)
        ]);

        selected.Should().Equal(b, a, c);
    }

    [Fact]
    public void BestMoments_RespectsMax()
    {
        var candidates = Enumerable.Range(0, 6)
            .Select(i => new BestMomentCandidate(Guid.NewGuid(), false, i, DateTime.Today.AddDays(-i)))
            .ToList();

        BestMomentSelector.Select(candidates, max: 3).Should().HaveCount(3);
        BestMomentSelector.Select([], max: 3).Should().BeEmpty();
    }
}
