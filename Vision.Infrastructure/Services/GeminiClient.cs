using System.Net;
using System.Text;
using System.Text.Json;
using Vision.Application.Abstractions;
using Vision.Application.Models;

namespace Vision.Infrastructure.Services;

// Client Google Gemini (generateContent) : la cle voyage uniquement dans
// l'en-tete x-goog-api-key, jamais dans l'URL. Meme politique qu'Anthropic :
// delai 120 s, une relance sur erreur transitoire, erreurs nettoyees.
public sealed class GeminiClient : IAiClient
{
    private readonly ISecretStore _secrets;
    private readonly HttpClient _http;

    public GeminiClient(ISecretStore secrets)
        : this(secrets, new HttpClient { Timeout = TimeSpan.FromSeconds(120) }) { }

    public GeminiClient(ISecretStore secrets, HttpClient http)
    {
        _secrets = secrets;
        _http = http;
    }

    public async Task<string> SendAsync(AiRequest request, CancellationToken cancellationToken = default)
    {
        var apiKey = await _secrets.GetAsync(SecretKeys.GeminiApiKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new AiApiException(
                "Assistant IA non configuré : la clé API Gemini est manquante (Paramètres > Intégrations).");

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{request.Model}:generateContent";
        var body = BuildBody(request);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, url);
                message.Headers.Add("x-goog-api-key", apiKey);
                message.Content = new StringContent(body, Encoding.UTF8, "application/json");

                using var response = await _http.SendAsync(message, cancellationToken);
                var text = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                    return ExtractText(text);

                var retryable = response.StatusCode == HttpStatusCode.TooManyRequests ||
                                (int)response.StatusCode >= 500;
                if (retryable && attempt == 0)
                {
                    await Task.Delay(500, cancellationToken);
                    continue;
                }
                throw new AiApiException(MapError(response.StatusCode, text), retryable);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (TaskCanceledException) when (attempt == 0)
            {
                await Task.Delay(500, cancellationToken);
            }
            catch (TaskCanceledException)
            {
                throw new AiApiException(
                    "Délai dépassé lors de la communication avec le service IA (120 secondes).");
            }
            catch (HttpRequestException) when (attempt == 0)
            {
                await Task.Delay(500, cancellationToken);
            }
            catch (HttpRequestException)
            {
                throw new AiApiException(
                    "Connexion au service IA impossible : vérifiez votre connexion internet.");
            }
        }
    }

    public async Task<string> TestAsync(string model, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(new AiRequest(
            model, "Tu réponds uniquement par le mot OK.", "Dis OK.",
            Array.Empty<AiImageFrame>(), MaxTokens: 16), cancellationToken);
        return response.Trim();
    }

    private static string BuildBody(AiRequest request)
    {
        var parts = new List<object>();
        foreach (var frame in request.Images)
        {
            parts.Add(new
            {
                inline_data = new
                {
                    mime_type = "image/jpeg",
                    data = Convert.ToBase64String(frame.JpegBytes)
                }
            });
        }
        parts.Add(new { text = request.UserText });

        var payload = new
        {
            systemInstruction = new { parts = new[] { new { text = request.SystemPrompt } } },
            contents = new[] { new { role = "user", parts } },
            generationConfig = new
            {
                responseMimeType = "application/json",
                maxOutputTokens = request.MaxTokens
            }
        };
        return JsonSerializer.Serialize(payload);
    }

    private static string ExtractText(string body)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(body); }
        catch (JsonException) { throw new AiApiException("Réponse inattendue du service IA."); }

        using (document)
        {
            var root = document.RootElement;

            // Blocage de securite ou de contenu : message clair plutot qu'un texte vide
            if (root.TryGetProperty("promptFeedback", out var feedback) &&
                feedback.TryGetProperty("blockReason", out var blockReason))
            {
                var reason = blockReason.GetString() ?? "";
                throw new AiApiException(
                    $"Contenu refusé par le service IA (motif : {reason}). " +
                    "Essayez avec un autre extrait de la vidéo.");
            }

            if (!root.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0)
                throw new AiApiException("Réponse vide du service IA.");

            var first = candidates[0];
            var finishReason = first.TryGetProperty("finishReason", out var finish)
                ? finish.GetString() ?? ""
                : "";
            if (string.Equals(finishReason, "SAFETY", StringComparison.OrdinalIgnoreCase))
                throw new AiApiException(
                    "Contenu refusé par le service IA pour des raisons de sécurité. " +
                    "Essayez avec un autre extrait de la vidéo.");

            if (!first.TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array)
                throw new AiApiException("Réponse inattendue du service IA.");

            var result = string.Concat(parts.EnumerateArray()
                .Where(part => part.TryGetProperty("text", out _))
                .Select(part => part.GetProperty("text").GetString() ?? ""));
            if (string.IsNullOrWhiteSpace(result))
                throw new AiApiException("Réponse vide du service IA.");
            return result;
        }
    }

    // Messages surs uniquement : jamais le corps complet, jamais la cle
    private static string MapError(HttpStatusCode status, string body)
    {
        var invalidKey = status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ||
                         body.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase) ||
                         body.Contains("API key not valid", StringComparison.OrdinalIgnoreCase);
        if (invalidKey)
            return "Clé API invalide ou révoquée. Vérifiez la clé dans Paramètres > Intégrations.";

        return (int)status switch
        {
            404 => "Modèle IA introuvable : vérifiez le nom du modèle dans Paramètres > Intégrations.",
            429 => "Trop de requêtes vers le service IA. Réessayez dans un moment.",
            400 => "Requête refusée par le service IA (images ou paramètres invalides).",
            >= 500 => "Le service IA est momentanément indisponible. Réessayez plus tard.",
            _ => $"Le service IA a refusé la requête (code {(int)status})."
        };
    }
}
