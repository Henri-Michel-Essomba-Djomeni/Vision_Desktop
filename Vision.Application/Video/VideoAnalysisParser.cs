using System.Text.Json;
using Vision.Application.Models;

namespace Vision.Application.Video;

// Analyse tolereante de la reponse de l'IA : JSON extrait meme entoure de
// balises markdown, champs manquants remplaces par des defauts, scores bornes.
public static class VideoAnalysisParser
{
    public static VideoAnalysisResult Parse(string? rawText)
    {
        var json = ExtractJson(rawText);
        JsonDocument document;
        try { document = JsonDocument.Parse(json); }
        catch (JsonException)
        {
            throw new VideoAnalysisParseException(
                "Réponse de l'IA illisible : JSON tronqué ou invalide. Relancez l'analyse.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new VideoAnalysisParseException(
                    "Réponse de l'IA illisible : aucun objet JSON exploitable. Relancez l'analyse.");

            return new VideoAnalysisResult(
                GetString(root, "summary"),
                GetSkill(root, "dribbling"),
                GetSkill(root, "passing"),
                GetSkill(root, "positioning"),
                GetSkill(root, "defending"),
                GetStringList(root, "strengths"),
                GetStringList(root, "improvements"),
                GetKeyMoments(root),
                GetStringList(root, "caveats"));
        }
    }

    // Retire les clotures markdown et garde le premier objet JSON complet
    public static string ExtractJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new VideoAnalysisParseException("Réponse vide du service d'IA.");

        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstBreak = trimmed.IndexOf('\n');
            trimmed = firstBreak >= 0 ? trimmed[(firstBreak + 1)..] : trimmed.TrimStart('`');
            var fence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (fence >= 0) trimmed = trimmed[..fence];
            trimmed = trimmed.Trim();
        }

        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        if (start < 0 || end < start)
            throw new VideoAnalysisParseException(
                "Réponse de l'IA illisible : aucun JSON trouvé. Relancez l'analyse.");
        return trimmed[start..(end + 1)];
    }

    private static AiSkillAnalysis GetSkill(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var skill) || skill.ValueKind != JsonValueKind.Object)
            return AiSkillAnalysis.Empty;

        return new AiSkillAnalysis(
            GetStringList(skill, "observations"),
            GetBoundedScore(skill, "score"),
            GetBoundedConfidence(skill, "confidence"));
    }

    private static IReadOnlyList<AiKeyMoment> GetKeyMoments(JsonElement root)
    {
        if (!root.TryGetProperty("keyMoments", out var moments) || moments.ValueKind != JsonValueKind.Array)
            return [];

        var result = new List<AiKeyMoment>();
        foreach (var moment in moments.EnumerateArray())
        {
            if (moment.ValueKind != JsonValueKind.Object) continue;
            var time = moment.TryGetProperty("timeSec", out var timeNode) &&
                       timeNode.ValueKind == JsonValueKind.Number
                ? Math.Max(0, timeNode.GetDouble())
                : 0;
            result.Add(new AiKeyMoment(time, GetString(moment, "description")));
        }
        return result;
    }

    private static int? GetBoundedScore(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var node) || node.ValueKind != JsonValueKind.Number)
            return null;
        return (int)Math.Clamp(Math.Round(node.GetDouble()), 0, 100);
    }

    private static double? GetBoundedConfidence(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var node) || node.ValueKind != JsonValueKind.Number)
            return null;
        return Math.Clamp(node.GetDouble(), 0, 1);
    }

    private static string GetString(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var node) && node.ValueKind == JsonValueKind.String
            ? node.GetString() ?? ""
            : "";

    private static IReadOnlyList<string> GetStringList(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var node) || node.ValueKind != JsonValueKind.Array)
            return [];
        return node.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString() ?? "")
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToList();
    }
}
