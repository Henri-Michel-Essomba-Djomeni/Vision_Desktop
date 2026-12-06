using FluentAssertions;
using Vision.Application.Models;
using Vision.Application.Video;
using Xunit;

namespace Vision.Tests;

// Parsing tolerant de la reponse IA : clotures markdown, bornes, champs manquants
public sealed class VideoAnalysisParserTests
{
    private const string ValidJson = """
        {
          "summary": "Bonne séquence dans l'ensemble.",
          "dribbling": { "observations": ["Conduite propre"], "score": 78, "confidence": 0.8 },
          "passing": { "observations": ["Passes vers l'avant"], "score": 65, "confidence": 0.6 },
          "positioning": { "observations": ["Bien placé"], "score": 70, "confidence": 0.7 },
          "strengths": ["Vitesse"],
          "improvements": ["Contrôles orientés"],
          "keyMoments": [{ "timeSec": 42, "description": "Débordement" }],
          "caveats": ["Images partielles"]
        }
        """;

    [Fact]
    public void ParsesValidJson()
    {
        var result = VideoAnalysisParser.Parse(ValidJson);

        result.Summary.Should().Be("Bonne séquence dans l'ensemble.");
        result.Dribbling.Score.Should().Be(78);
        result.Dribbling.Confidence.Should().BeApproximately(0.8, 0.001);
        result.Dribbling.Observations.Should().ContainSingle().Which.Should().Be("Conduite propre");
        result.Strengths.Should().ContainSingle().Which.Should().Be("Vitesse");
        result.KeyMoments.Should().ContainSingle().Which.TimeSec.Should().Be(42);
        // Section absente ou invalide : defauts toleres
        result.Defending.Score.Should().BeNull();
        result.Positioning.Score.Should().Be(70);
    }

    [Fact]
    public void ParsesFencedJson()
    {
        var fenced = "Voici l'analyse :\n```json\n" + ValidJson + "\n```";
        var result = VideoAnalysisParser.Parse(fenced);
        result.Summary.Should().StartWith("Bonne séquence");
    }

    [Fact]
    public void RejectsTruncatedJson()
    {
        var act = () => VideoAnalysisParser.Parse("{\"summary\":\"tronqué\",\"dribbling\":{" );
        act.Should().Throw<VideoAnalysisParseException>().Which.Message.Should().Contain("illisible");
    }

    [Fact]
    public void RejectsPlainTextWithoutJson()
    {
        var act = () => VideoAnalysisParser.Parse("Le joueur a bien joué, aucun JSON ici.");
        act.Should().Throw<VideoAnalysisParseException>().Which.Message.Should().Contain("illisible");
    }

    [Fact]
    public void ClampsScoresAndConfidence()
    {
        var result = VideoAnalysisParser.Parse(
            """{"summary":"x","dribbling":{"observations":[],"score":150,"confidence":2},"passing":{"observations":[],"score":-5,"confidence":-1}}""");

        result.Dribbling.Score.Should().Be(100);
        result.Dribbling.Confidence.Should().BeApproximately(1, 0.001);
        result.Passing.Score.Should().Be(0);
        result.Passing.Confidence.Should().BeApproximately(0, 0.001);
    }

    [Fact]
    public void MissingFields_DefaultToEmpty()
    {
        var result = VideoAnalysisParser.Parse("{}");
        result.Summary.Should().BeEmpty();
        result.Dribbling.Observations.Should().BeEmpty();
        result.Strengths.Should().BeEmpty();
        result.KeyMoments.Should().BeEmpty();
    }
}
