using FluentAssertions;
using Vision.Application.Notifications;

namespace Vision.Tests;

// Regles pures des codes de liaison Telegram
public sealed class TelegramLinkCodesTests
{
    [Fact]
    public void Generated_code_has_expected_length_and_alphabet()
    {
        for (var i = 0; i < 50; i++)
        {
            var code = TelegramLinkCodes.Generate();
            code.Should().HaveLength(TelegramLinkCodes.Length);
            code.Should().MatchRegex("^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]+$");
        }
    }

    [Theory]
    [InlineData("/start ABC234", "ABC234")]
    [InlineData("/START abc234", "ABC234")]
    [InlineData("  /start  K7M9PQ  ", "K7M9PQ")]
    public void TryParseStart_accepts_valid_start_message(string text, string expected)
    {
        TelegramLinkCodes.TryParseStart(text, out var code).Should().BeTrue();
        code.Should().Be(expected);
    }

    [Theory]
    [InlineData("ABC234")]
    [InlineData("/stop ABC234")]
    [InlineData("/start")]
    [InlineData("")]
    public void TryParseStart_rejects_invalid_message(string text)
    {
        TelegramLinkCodes.TryParseStart(text, out _).Should().BeFalse();
    }

    [Fact]
    public void Matches_is_case_insensitive_on_message_and_trimmed_code()
    {
        TelegramLinkCodes.Matches("/start abc234", " ABC234 ").Should().BeTrue();
    }

    [Fact]
    public void Matches_rejects_wrong_code()
    {
        TelegramLinkCodes.Matches("/start ABC234", "ZZZZZZ").Should().BeFalse();
    }

    [Fact]
    public void Expiry_uses_ten_minutes_lifetime()
    {
        TelegramLinkCodes.Lifetime.Should().Be(TimeSpan.FromMinutes(10));

        var start = new DateTime(2026, 1, 1, 10, 0, 0);
        TelegramLinkCodes.IsExpired(start.Add(TelegramLinkCodes.Lifetime), start.AddMinutes(9)).Should().BeFalse();
        TelegramLinkCodes.IsExpired(start.Add(TelegramLinkCodes.Lifetime), start.AddMinutes(10)).Should().BeTrue();
    }
}
