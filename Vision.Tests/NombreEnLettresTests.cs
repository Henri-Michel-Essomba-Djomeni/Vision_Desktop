using FluentAssertions;
using Vision.Application.Speech;
using Xunit;

namespace Vision.Tests;

// Nombres en toutes lettres pour la voix (0 a 100, espaces sans tirets)
public sealed class NombreEnLettresTests
{
    [Theory]
    [InlineData(0, "zéro")]
    [InlineData(1, "un")]
    [InlineData(9, "neuf")]
    [InlineData(10, "dix")]
    [InlineData(11, "onze")]
    [InlineData(16, "seize")]
    [InlineData(17, "dix sept")]
    [InlineData(20, "vingt")]
    [InlineData(21, "vingt et un")]
    [InlineData(22, "vingt deux")]
    [InlineData(31, "trente et un")]
    [InlineData(45, "quarante cinq")]
    [InlineData(61, "soixante et un")]
    [InlineData(70, "soixante dix")]
    [InlineData(71, "soixante et onze")]
    [InlineData(72, "soixante douze")]
    [InlineData(77, "soixante dix sept")]
    [InlineData(79, "soixante dix neuf")]
    [InlineData(80, "quatre vingts")]
    [InlineData(81, "quatre vingt un")]
    [InlineData(89, "quatre vingt neuf")]
    [InlineData(90, "quatre vingt dix")]
    [InlineData(91, "quatre vingt onze")]
    [InlineData(99, "quatre vingt dix neuf")]
    [InlineData(100, "cent")]
    public void Converts_0_To_100(int value, string expected)
    {
        NombreEnLettres.ToWords(value).Should().Be(expected);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Rejects_OutOfRange(int value)
    {
        var act = () => NombreEnLettres.ToWords(value);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
