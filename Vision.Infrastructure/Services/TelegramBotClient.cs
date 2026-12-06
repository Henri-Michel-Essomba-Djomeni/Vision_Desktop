using System.Net;
using System.Text;
using System.Text.Json;
using Vision.Application.Abstractions;
using Vision.Application.Models;

namespace Vision.Infrastructure.Services;

// Client HTTP minimal de l'API Bot Telegram (getMe, getUpdates, sendMessage).
// Le jeton reste dans l'URL d'appel mais n'est jamais place dans une exception ou un log.
public sealed class TelegramBotClient : ITelegramBotClient
{
    private const string BaseUrl = "https://api.telegram.org";
    private readonly ISecretStore _secrets;
    private readonly HttpClient _http;

    public TelegramBotClient(ISecretStore secrets, HttpClient http)
    {
        _secrets = secrets;
        _http = http;
    }

    public TelegramBotClient(ISecretStore secrets)
        : this(secrets, new HttpClient { Timeout = TimeSpan.FromSeconds(10) }) { }

    public async Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default)
    {
        var token = await _secrets.GetAsync(SecretKeys.TelegramBotToken, cancellationToken);
        return !string.IsNullOrWhiteSpace(token);
    }

    public async Task<TelegramBotInfo> GetMeAsync(CancellationToken cancellationToken = default)
    {
        using var document = await CallAsync("getMe", null, retry: false, cancellationToken);
        if (!document.RootElement.TryGetProperty("result", out var result) ||
            result.ValueKind != JsonValueKind.Object)
            throw new TelegramApiException("Réponse inattendue de Telegram.");

        return new TelegramBotInfo(
            result.TryGetProperty("id", out var id) ? id.GetRawText().Trim('"') : "",
            result.TryGetProperty("first_name", out var firstName) ? firstName.GetString() ?? "" : "",
            result.TryGetProperty("username", out var username) ? username.GetString() ?? "" : "");
    }

    public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long offset,
        CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object?> { ["timeout"] = 0 };
        if (offset > 0) payload["offset"] = offset;

        using var document = await CallAsync("getUpdates", payload, retry: false, cancellationToken);
        if (!document.RootElement.TryGetProperty("result", out var result) ||
            result.ValueKind != JsonValueKind.Array)
            return Array.Empty<TelegramUpdate>();

        var updates = new List<TelegramUpdate>();
        foreach (var item in result.EnumerateArray())
        {
            var updateId = item.TryGetProperty("update_id", out var uid) && uid.TryGetInt64(out var id) ? id : 0;
            string? chatId = null, text = null, username = null;

            if (item.TryGetProperty("message", out var message))
            {
                text = message.TryGetProperty("text", out var textNode) ? textNode.GetString() : null;
                if (message.TryGetProperty("chat", out var chat) && chat.TryGetProperty("id", out var chatNode))
                    chatId = chatNode.ValueKind == JsonValueKind.Number
                        ? chatNode.GetInt64().ToString()
                        : chatNode.GetString();
                if (message.TryGetProperty("from", out var from) && from.TryGetProperty("username", out var userNode))
                    username = userNode.GetString();
            }

            updates.Add(new TelegramUpdate(updateId, chatId, text, username));
        }
        return updates;
    }

    public async Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["chat_id"] = chatId,
            ["text"] = text
            // Pas de parse_mode : texte brut, aucune injection HTML/Markdown
        };

        // Une seule relance sur erreur transitoire (reseau, timeout, 429, 5xx)
        using var document = await CallAsync("sendMessage", payload, retry: true, cancellationToken);
    }

    private async Task<JsonDocument> CallAsync(string method, Dictionary<string, object?>? payload,
        bool retry, CancellationToken cancellationToken)
    {
        var token = await _secrets.GetAsync(SecretKeys.TelegramBotToken, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
            throw new TelegramApiException("Le jeton du bot Telegram n'est pas configuré.");

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var url = $"{BaseUrl}/bot{token}/{method}";
                using var request = new HttpRequestMessage(HttpMethod.Post, url);
                if (payload != null)
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8,
                        "application/json");

                using var response = await _http.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    var retryable = response.StatusCode == HttpStatusCode.TooManyRequests ||
                                    (int)response.StatusCode >= 500;
                    throw new TelegramApiException(MapError(response.StatusCode), retryable);
                }

                JsonDocument document;
                try { document = JsonDocument.Parse(body); }
                catch (JsonException) { throw new TelegramApiException("Réponse inattendue de Telegram."); }

                if (!document.RootElement.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
                {
                    document.Dispose();
                    throw new TelegramApiException("Telegram a refusé la requête.");
                }
                return document;
            }
            catch (TelegramApiException ex) when (retry && ex.Retryable && attempt == 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Delai HttpClient depasse : on relance une fois si demande
                if (retry && attempt == 0) continue;
                throw new TelegramApiException("Délai dépassé lors de la communication avec Telegram.");
            }
            catch (HttpRequestException)
            {
                if (retry && attempt == 0) continue;
                throw new TelegramApiException("Connexion à Telegram impossible.");
            }
        }
    }

    // Messages surs : jamais le jeton, jamais le corps brut de la reponse
    private static string MapError(HttpStatusCode status) => (int)status switch
    {
        401 or 403 => "Jeton du bot Telegram invalide ou révoqué.",
        404 => "Bot Telegram introuvable.",
        429 => "Trop de requêtes vers Telegram. Réessayez plus tard.",
        >= 500 => "Le service Telegram est indisponible.",
        _ => $"Telegram a refusé la requête (code {(int)status})."
    };
}
