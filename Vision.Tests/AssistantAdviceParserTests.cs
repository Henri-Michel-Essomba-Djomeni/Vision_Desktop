using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Video;
using Xunit;

namespace Vision.Tests;

// Parsing du conseil IA : valide, tronque, hors format, champs manquants, priorites
public sealed class AssistantAdviceParserTests
{
    [Fact]
    public void ParsesValidAdvice()
    {
        const string json = """
            {
              "title": "Plan de la semaine",
              "summary": "Charge bien répartie.",
              "recommendations": [
                { "title": "Séance courte", "detail": "20 minutes de gainage", "priority": "haute" },
                { "title": "Sommeil", "detail": "8 heures conseillées", "priority": "basse" }
              ],
              "cautions": ["Éviter les sprints répétés"]
            }
            """;

        var advice = AssistantAdviceParser.Parse(json);

        advice.Title.Should().Be("Plan de la semaine");
        advice.Summary.Should().Be("Charge bien répartie.");
        advice.Recommendations.Should().HaveCount(2);
        advice.Recommendations[0].Priority.Should().Be("haute");
        advice.Cautions.Should().ContainSingle().Which.Should().Be("Éviter les sprints répétés");
    }

    [Fact]
    public void ParsesFencedJson()
    {
        var advice = AssistantAdviceParser.Parse("```json\n{\"title\":\"T\",\"summary\":\"S\"}\n```");
        advice.Title.Should().Be("T");
    }

    [Fact]
    public void RejectsTruncatedJson()
    {
        var act = () => AssistantAdviceParser.Parse("{\"title\":\"T\",\"recommendations\":[");
        act.Should().Throw<AssistantParseException>().Which.Message.Should().Contain("illisible");
    }

    [Fact]
    public void RejectsPlainText()
    {
        var act = () => AssistantAdviceParser.Parse("Voici mon conseil en texte libre.");
        act.Should().Throw<AssistantParseException>().Which.Message.Should().Contain("illisible");
    }

    [Fact]
    public void MissingFields_DefaultAndPriorityNormalization()
    {
        var advice = AssistantAdviceParser.Parse(
            """{"recommendations":[{"title":"X","detail":"Y","priority":"critique"},{"title":"Z","detail":"W","priority":"HAUTE"}]}""");

        advice.Title.Should().BeEmpty();
        advice.Cautions.Should().BeEmpty();
        advice.Recommendations[0].Priority.Should().Be("moyenne");
        advice.Recommendations[1].Priority.Should().Be("haute");
    }
}
