using System.Text.Json;
using Vision.Application.Models;

namespace Vision.Application.Video;

// Analyse tolerante du conseil IA : JSON extrait des clotures markdown si present,
// champs manquants remplaces par des defauts, priorites normalisees.
public static class AssistantAdviceParser
{
    public static AssistantAdvice Parse(string? rawText)
    {
        var json = ExtractJson(rawText);
        JsonDocument document;
        try { document = JsonDocument.Parse(json); }
        catch (JsonException)
        {
            throw new AssistantParseException(
                "Réponse de l'IA illisible : JSON tronqué ou invalide. Relancez la génération.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new AssistantParseException(
                    "Réponse de l'IA illisible : aucun objet JSON exploitable. Relancez la génération.");

            return new AssistantAdvice(
                GetString(root, "title"),
                GetString(root, "summary"),
                GetRecommendations(root),
                GetStringList(root, "cautions"));
        }
    }

    public static string ExtractJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new AssistantParseException("Réponse vide du service d'IA.");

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
            throw new AssistantParseException(
                "Réponse de l'IA illisible : aucun JSON trouvé. Relancez la génération.");
        return trimmed[start..(end + 1)];
    }

    private static IReadOnlyList<AssistantRecommendation> GetRecommendations(JsonElement root)
    {
        if (!root.TryGetProperty("recommendations", out var items) || items.ValueKind != JsonValueKind.Array)
            return [];

        var result = new List<AssistantRecommendation>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            result.Add(new AssistantRecommendation(
                GetString(item, "title"),
                GetString(item, "detail"),
                NormalizePriority(GetString(item, "priority"))));
        }
        return result;
    }

    // haute | moyenne | basse uniquement ; toute autre valeur devient moyenne
    public static string NormalizePriority(string? priority) =>
        priority?.Trim().ToLowerInvariant() switch
        {
            "haute" => "haute",
            "basse" => "basse",
            _ => "moyenne"
        };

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
