using FluentAssertions;
using Vision.Application.Display;
using Xunit;

namespace Vision.Tests;

// Texte lisible des objets de liste : priorites Label > Name > FullName > repli ToString
public sealed class DisplayTextTests
{
    private sealed record LabelAndName(string Label, string Name);
    private sealed record NameOnly(string Name);
    private sealed record FullNameOnly(string FullName);
    private sealed record NoReadableProperty(int Value);
    private sealed class EmptyLabel { public string Label => ""; public string Name => "Repli Nom"; }
    private sealed class CustomToString { public override string ToString() => "texte custom"; }

    [Fact]
    public void Label_WinsOverName()
    {
        DisplayText.Resolve(new LabelAndName("Libellé", "Nom")).Should().Be("Libellé");
    }

    [Fact]
    public void FallsBackToName_ThenFullName()
    {
        DisplayText.Resolve(new NameOnly("Nom seul")).Should().Be("Nom seul");
        DisplayText.Resolve(new FullNameOnly("Lina Moreau")).Should().Be("Lina Moreau");
    }

    [Fact]
    public void EmptyLabel_FallsThroughToName()
    {
        DisplayText.Resolve(new EmptyLabel()).Should().Be("Repli Nom");
    }

    [Fact]
    public void Null_BecomesEmpty_AndString_PassesThrough()
    {
        DisplayText.Resolve(null).Should().Be("");
        DisplayText.Resolve("déjà du texte").Should().Be("déjà du texte");
    }

    [Fact]
    public void WithoutReadableProperty_FallsBackToToString()
    {
        DisplayText.Resolve(new CustomToString()).Should().Be("texte custom");
        // Le repli record reste le ToString brut (Debug.Fail en DEBUG, hors test)
        DisplayText.LooksLikeRecordToString(new NoReadableProperty(3).ToString())
            .Should().BeTrue();
    }

    [Theory]
    [InlineData("PlayerChoice { Id = 1 }", true)]
    [InlineData("Option { Label = Ailier }", true)]
    [InlineData("Texte tout à fait normal", false)]
    [InlineData("Vision { le club }", false)]
    public void DetectsRecordToString(string text, bool expected)
    {
        DisplayText.LooksLikeRecordToString(text).Should().Be(expected);
    }
}
