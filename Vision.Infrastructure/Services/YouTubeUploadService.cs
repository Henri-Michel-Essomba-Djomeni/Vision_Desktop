using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Vision.Application.Abstractions;
using Vision.Application.Models;

namespace Vision.Infrastructure.Services;

// Envoi YouTube Data v3 en protocole resumable : initialisation, puis
// tranches de 8 Mo avec progression, une relance par tranche, erreurs propres.
public sealed class YouTubeUploadService : IYouTubeUploadService
{
    private const int ChunkSize = 8 * 1024 * 1024;

    private readonly IYouTubeAuthService _auth;
    private readonly HttpClient _http;

    public YouTubeUploadService(IYouTubeAuthService auth)
        : this(auth, new HttpClient { Timeout = Timeout.InfiniteTimeSpan }) { }

    public YouTubeUploadService(IYouTubeAuthService auth, HttpClient http)
    {
        _auth = auth;
        _http = http;
    }

    public async Task<YouTubeUploadResult> UploadAsync(YouTubeUploadRequest request,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(request.FilePath))
            throw new YouTubeApiException("Le fichier vidéo est introuvable sur le disque.");
        var fileInfo = new FileInfo(request.FilePath);
        if (fileInfo.Length == 0)
            throw new YouTubeApiException("Le fichier vidéo est vide.");

        var title = request.Title.Trim();
        if (title.Length > 100) title = title[..100];
        if (string.IsNullOrWhiteSpace(title)) title = "Vidéo Vision";
        var description = request.Description.Length > 5000 ? request.Description[..5000] : request.Description;
        var privacy = request.PrivacyStatus is "unlisted" or "public" ? request.PrivacyStatus : "private";

        var token = await _auth.GetAccessTokenAsync(cancellationToken: cancellationToken);
        var sessionUrl = await InitiateAsync(token, request, title, description, privacy, cancellationToken);

        await using var stream = new FileStream(request.FilePath, FileMode.Open, FileAccess.Read,
            FileShare.Read, ChunkSize, useAsync: true);
        var total = fileInfo.Length;
        long position = 0;
        var refreshed = false;

        while (position < total)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = total - position;
            var count = (int)Math.Min(ChunkSize, remaining);
            var chunk = new byte[count];
            var read = await stream.ReadAsync(chunk.AsMemory(0, count), cancellationToken);
            if (read == 0) break;
            if (read != count) chunk = chunk[..read];

            var (done, videoId, currentToken, wasRefreshed) = await UploadChunkAsync(
                sessionUrl, chunk, position, total, request.FilePath, token, refreshed, cancellationToken);
            token = currentToken;
            refreshed = wasRefreshed;
            position += read;
            progress?.Report(Math.Clamp(position * 100.0 / total, 0, 100));
            if (done && !string.IsNullOrEmpty(videoId))
                return new YouTubeUploadResult(videoId, $"https://www.youtube.com/watch?v={videoId}");
        }

        throw new YouTubeApiException("Réponse inattendue de YouTube pendant l'envoi (identifiant absent).");
    }

    private async Task<string> InitiateAsync(string token, YouTubeUploadRequest request,
        string title, string description, string privacy, CancellationToken cancellationToken)
    {
        var size = new FileInfo(request.FilePath).Length;
        var metadata = new
        {
            snippet = new
            {
                title,
                description,
                categoryId = "17" // Sport
            },
            status = new { privacyStatus = privacy }
        };
        var body = JsonSerializer.Serialize(metadata);

        for (var attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post,
                    "https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&part=snippet,status");
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                message.Headers.Add("X-Upload-Content-Type", MimeTypeFor(request.FilePath));
                message.Headers.Add("X-Upload-Content-Length", size.ToString());
                message.Content = new StringContent(body, Encoding.UTF8, "application/json");
                response = await _http.SendAsync(message, cancellationToken);
            }
            catch (HttpRequestException) when (attempt == 0)
            {
                await Task.Delay(500, cancellationToken);
                continue;
            }

            using (response)
            {
                if (response.IsSuccessStatusCode &&
                    response.Headers.Location is { } location)
                    return location.ToString();

                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
                {
                    token = await _auth.GetAccessTokenAsync(forceRefresh: true, cancellationToken);
                    continue;
                }
                var retryable = response.StatusCode == HttpStatusCode.TooManyRequests ||
                                (int)response.StatusCode >= 500;
                if (retryable && attempt == 0)
                {
                    await Task.Delay(500, cancellationToken);
                    continue;
                }
                throw new YouTubeApiException(MapError(response.StatusCode, errorBody), retryable,
                    (int)response.StatusCode);
            }
        }
    }

    private async Task<(bool Done, string? VideoId, string Token, bool Refreshed)> UploadChunkAsync(
        string sessionUrl, byte[] chunk, long start, long total, string filePath, string token,
        bool refreshed, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Put, sessionUrl);
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var content = new ByteArrayContent(chunk);
                content.Headers.ContentType = new MediaTypeHeaderValue(MimeTypeFor(filePath));
                content.Headers.ContentRange = new ContentRangeHeaderValue(start, start + chunk.Length - 1, total);
                message.Content = content;
                response = await _http.SendAsync(message, cancellationToken);
            }
            catch (HttpRequestException) when (attempt == 0)
            {
                await Task.Delay(500, cancellationToken);
                continue;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            using (response)
            {
                if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created)
                {
                    var text = await response.Content.ReadAsStringAsync(cancellationToken);
                    return (true, ParseVideoId(text), token, refreshed);
                }
                if (response.StatusCode is HttpStatusCode.Continue ||
                    (HttpStatusCode)308 == response.StatusCode)
                    return (false, null, token, refreshed);

                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                if (response.StatusCode == HttpStatusCode.Unauthorized && !refreshed)
                {
                    refreshed = true;
                    token = await _auth.GetAccessTokenAsync(forceRefresh: true, cancellationToken);
                    if (attempt == 0) continue;
                    throw new YouTubeApiException(MapError(response.StatusCode, errorBody), statusCode: 401);
                }
                var retryable = response.StatusCode == HttpStatusCode.TooManyRequests ||
                                (int)response.StatusCode >= 500;
                if (retryable && attempt == 0)
                {
                    await Task.Delay(500, cancellationToken);
                    continue;
                }
                throw new YouTubeApiException(MapError(response.StatusCode, errorBody), retryable,
                    (int)response.StatusCode);
            }
        }
    }

    private static string? ParseVideoId(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
        }
        catch { return null; }
    }

    private static string MimeTypeFor(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".mov" => "video/quicktime",
        ".avi" => "video/x-msvideo",
        ".mkv" => "video/x-matroska",
        ".webm" => "video/webm",
        _ => "video/mp4"
    };

    // Messages surs uniquement : jamais un jeton, jamais le corps complet
    private static string MapError(HttpStatusCode status, string body)
    {
        if (body.Contains("quotaExceeded", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("dailyLimitExceeded", StringComparison.OrdinalIgnoreCase))
        {
            return "Quota YouTube dépassé pour aujourd'hui : les vidéos ne peuvent pas être envoyées " +
                   "avant la remise à zéro du quota (minuit, heure du Pacifique). Réessayez demain.";
        }

        return (int)status switch
        {
            400 => "Requête refusée par YouTube (métadonnées ou fichier invalides).",
            401 => "Jeton d'accès refusé : reconnectez le canal YouTube dans Paramètres > Intégrations.",
            403 => "Envoi refusé par YouTube (droits insuffisants sur le canal).",
            404 => "Ressource YouTube introuvable.",
            429 => "Trop de requêtes vers YouTube. Réessayez dans un moment.",
            >= 500 => "Le service YouTube est momentanément indisponible. Réessayez plus tard.",
            _ => $"YouTube a refusé l'envoi (code {(int)status})."
        };
    }
}
