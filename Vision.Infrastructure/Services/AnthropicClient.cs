using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Vision.Application.Abstractions;
using Vision.Application.Models;

namespace Vision.Infrastructure.Services;

// Client Anthropic (API Messages) : images base64 + texte, delai 120 s,
// une relance sur erreur transitoire. La cle n'apparait jamais dans les erreurs.
public sealed class AnthropicClient : IAiClient
{
    private const string ApiUrl = "https://api.anthropic.com/v1/messages";
    private const string ApiVersion = "2023-06-01";

    private readonly ISecretStore _secrets;
    private readonly HttpClient _http;

    public AnthropicClient(ISecretStore secrets)
        : this(secrets, new HttpClient { Timeout = TimeSpan.FromSeconds(120) }) { }

    public AnthropicClient(ISecretStore secrets, HttpClient http)
    {
        _secrets = secrets;
        _http = http;
    }

    public async Task<string> SendAsync(AiRequest request, CancellationToken cancellationToken = default)
    {
        var apiKey = await _secrets.GetAsync(SecretKeys.AiApiKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new AiApiException(
                "Assistant IA non configuré : la clé API est manquante (Paramètres > Intégrations).");

        var body = BuildBody(request);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, ApiUrl);
                message.Headers.Add("x-api-key", apiKey);
                message.Headers.Add("anthropic-version", ApiVersion);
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
                throw new AiApiException(MapError(response.StatusCode), retryable);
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
        var content = new List<object>();
        foreach (var frame in request.Images)
        {
            content.Add(new
            {
                type = "image",
                source = new
                {
                    type = "base64",
                    media_type = "image/jpeg",
                    data = Convert.ToBase64String(frame.JpegBytes)
                }
            });
        }
        content.Add(new { type = "text", text = request.UserText });

        var payload = new
        {
            model = request.Model,
            max_tokens = request.MaxTokens,
            system = request.SystemPrompt,
            messages = new[] { new { role = "user", content } }
        };
        return JsonSerializer.Serialize(payload);
    }

    private static string ExtractText(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.Array)
                throw new AiApiException("Réponse inattendue du service IA.");

            var texts = content.EnumerateArray()
                .Where(block => block.TryGetProperty("type", out var type) &&
                                type.GetString() == "text" &&
                                block.TryGetProperty("text", out _))
                .Select(block => block.GetProperty("text").GetString() ?? "");
            var result = string.Concat(texts);
            if (string.IsNullOrWhiteSpace(result))
                throw new AiApiException("Réponse vide du service IA.");
            return result;
        }
        catch (JsonException)
        {
            throw new AiApiException("Réponse inattendue du service IA.");
        }
    }

    // Messages surs uniquement : jamais le corps de la reponse, jamais la cle
    private static string MapError(HttpStatusCode status) => (int)status switch
    {
        401 or 403 => "Clé API invalide ou révoquée. Vérifiez la clé dans Paramètres > Intégrations.",
        404 => "Modèle IA introuvable : vérifiez le nom du modèle dans Paramètres > Intégrations.",
        429 => "Trop de requêtes vers le service IA. Réessayez dans un moment.",
        400 => "Requête refusée par le service IA (images ou paramètres invalides).",
        >= 500 => "Le service IA est momentanément indisponible. Réessayez plus tard.",
        _ => $"Le service IA a refusé la requête (code {(int)status})."
    };
}
