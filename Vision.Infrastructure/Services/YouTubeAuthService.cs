using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Application.YouTube;

namespace Vision.Infrastructure.Services;

// Connexion YouTube : OAuth 2.0 bureau avec PKCE et redirection locale
// 127.0.0.1 sur port libre, jeton d'actualisation DPAPI, jamais en base.
public sealed class YouTubeAuthService : IYouTubeAuthService
{
    public const string ChannelNameSettingKey = "youtube.channelName";
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromMinutes(3);

    private readonly ISecretStore _secrets;
    private readonly ICurrentUserContext _user;
    private readonly IAppSettingService _appSettings;
    private readonly HttpClient _http;
    private readonly Action<string>? _browserOpener;

    private string? _cachedAccessToken;
    private DateTimeOffset _accessTokenExpiresAt;

    public YouTubeAuthService(ISecretStore secrets, ICurrentUserContext user, IAppSettingService appSettings,
        HttpClient? http = null, Action<string>? browserOpener = null)
    {
        _secrets = secrets;
        _user = user;
        _appSettings = appSettings;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _browserOpener = browserOpener;
    }

    public async Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) =>
        !string.IsNullOrWhiteSpace(await _secrets.GetAsync(SecretKeys.YouTubeClientId, cancellationToken)) &&
        !string.IsNullOrWhiteSpace(await _secrets.GetAsync(SecretKeys.YouTubeClientSecret, cancellationToken));

    public async Task<bool> IsConnectedAsync(CancellationToken cancellationToken = default) =>
        !string.IsNullOrWhiteSpace(await _secrets.GetAsync(SecretKeys.YouTubeRefreshToken, cancellationToken));

    public async Task<string?> GetChannelNameAsync(CancellationToken cancellationToken = default)
    {
        if (_user.UserId == Guid.Empty) return null;
        var name = await _appSettings.GetAsync(_user.UserId, ChannelNameSettingKey, cancellationToken);
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    public async Task<string> ConnectAsync(IProgress<string>? steps = null,
        CancellationToken cancellationToken = default)
    {
        var clientId = await _secrets.GetAsync(SecretKeys.YouTubeClientId, cancellationToken);
        var clientSecret = await _secrets.GetAsync(SecretKeys.YouTubeClientSecret, cancellationToken);
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new YouTubeApiException(
                "Identifiants YouTube manquants : renseignez l'ID client et le secret client dans Paramètres > Intégrations.");

        var port = FindFreePort();
        var redirectUri = $"http://127.0.0.1:{port}/";
        var state = Guid.NewGuid().ToString("N");
        var verifier = YouTubeOAuth.GenerateVerifier();
        var challenge = YouTubeOAuth.ComputeChallenge(verifier);
        var url = YouTubeOAuth.BuildAuthorizationUrl(clientId, redirectUri, challenge, state);

        steps?.Report("Ouverture du navigateur pour la connexion Google…");
        OpenBrowser(url);

        steps?.Report("En attente de la confirmation dans le navigateur…");
        var callback = await WaitForCallbackAsync(port, state, CallbackTimeout, cancellationToken);
        if (string.IsNullOrWhiteSpace(callback.Code))
            throw new YouTubeApiException("Connexion Google annulée ou incomplète : aucun code reçu.");

        steps?.Report("Échange du code contre les jetons…");
        var body = YouTubeOAuth.BuildCodeExchangeBody(callback.Code, clientId, clientSecret, verifier, redirectUri);
        var tokens = await PostTokenAsync(body, cancellationToken);
        if (!string.IsNullOrWhiteSpace(tokens.RefreshToken))
            await _secrets.SetAsync(SecretKeys.YouTubeRefreshToken, tokens.RefreshToken, cancellationToken);
        CacheToken(tokens);

        steps?.Report("Lecture du nom de la chaîne…");
        var channelName = await FetchChannelNameAsync(tokens.AccessToken, cancellationToken)
                          ?? "Chaîne connectée";
        if (_user.UserId != Guid.Empty)
            await _appSettings.SetAsync(_user.UserId, ChannelNameSettingKey, channelName, cancellationToken);
        return channelName;
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _secrets.RemoveAsync(SecretKeys.YouTubeRefreshToken, cancellationToken);
        _cachedAccessToken = null;
        _accessTokenExpiresAt = default;
        if (_user.UserId != Guid.Empty)
            await _appSettings.SetAsync(_user.UserId, ChannelNameSettingKey, "", cancellationToken);
    }

    public async Task<string> GetAccessTokenAsync(bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        if (!forceRefresh && !string.IsNullOrEmpty(_cachedAccessToken) &&
            _accessTokenExpiresAt > DateTimeOffset.UtcNow.AddSeconds(30))
            return _cachedAccessToken;

        var refreshToken = await _secrets.GetAsync(SecretKeys.YouTubeRefreshToken, cancellationToken);
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new YouTubeApiException(
                "YouTube n'est pas connecté : connectez un canal dans Paramètres > Intégrations.");
        var clientId = await _secrets.GetAsync(SecretKeys.YouTubeClientId, cancellationToken);
        var clientSecret = await _secrets.GetAsync(SecretKeys.YouTubeClientSecret, cancellationToken);
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new YouTubeApiException(
                "Identifiants YouTube manquants : renseignez-les dans Paramètres > Intégrations.");

        var tokens = await PostTokenAsync(
            YouTubeOAuth.BuildRefreshBody(refreshToken, clientId, clientSecret), cancellationToken);
        CacheToken(tokens);
        return tokens.AccessToken;
    }

    // Attente de la redirection locale Google (annulable, delai 3 minutes par defaut)
    public async Task<YouTubeOAuth.CallbackResult> WaitForCallbackAsync(int port, string expectedState,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);
            HttpListenerContext context;
            var contextTask = listener.GetContextAsync();
            var finished = await Task.WhenAny(contextTask, Task.Delay(timeout, timeoutCts.Token));
            if (finished != contextTask)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw new OperationCanceledException(cancellationToken);
                throw new YouTubeApiException(
                    "Délai dépassé (3 minutes) en attente de la connexion Google. Réessayez.");
            }
            context = await contextTask;

            var result = YouTubeOAuth.ParseCallback(context.Request.RawUrl ?? "");
            var ok = result.Error == null && result.Code != null && result.State == expectedState;
            var html = ok
                ? "<html><body style='font-family:sans-serif'>Connexion reçue, vous pouvez fermer cet onglet.</body></html>"
                : "<html><body style='font-family:sans-serif'>Connexion refusée ou invalide, fermez cet onglet et réessayez dans Vision.</body></html>";
            var bytes = Encoding.UTF8.GetBytes(html);
            context.Response.StatusCode = ok ? 200 : 400;
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes, timeoutCts.Token);
            context.Response.Close();

            if (result.Error != null)
                throw new YouTubeApiException($"Connexion Google refusée ({result.Error}). Réessayez.");
            if (result.State != expectedState)
                throw new YouTubeApiException("Réponse de connexion Google invalide (état incorrect). Réessayez.");
            return result;
        }
        finally
        {
            try { listener.Stop(); } catch { /* deja arrete */ }
            try { listener.Close(); } catch { /* deja ferme */ }
        }
    }

    public static int FindFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try { return ((IPEndPoint)listener.LocalEndpoint).Port; }
        finally { listener.Stop(); }
    }

    private sealed record TokenResponse(string AccessToken, string? RefreshToken, int ExpiresIn);

    private async Task<TokenResponse> PostTokenAsync(string formBody, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            using var content = new StringContent(formBody, Encoding.UTF8, "application/x-www-form-urlencoded");
            response = await _http.PostAsync(YouTubeOAuth.TokenEndpoint, content, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw new YouTubeApiException(
                "Connexion au service Google impossible : vérifiez votre connexion internet.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new YouTubeApiException("Délai dépassé lors de la communication avec Google.");
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                if (text.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase))
                    throw new YouTubeApiException(
                        "La connexion YouTube a expiré : reconnectez le canal dans Paramètres > Intégrations.",
                        statusCode: (int)response.StatusCode);
                throw new YouTubeApiException(
                    $"Google a refusé l'échange de jetons (code {(int)response.StatusCode}).",
                    statusCode: (int)response.StatusCode);
            }

            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var access = root.TryGetProperty("access_token", out var accessNode) ? accessNode.GetString() : null;
            if (string.IsNullOrWhiteSpace(access))
                throw new YouTubeApiException("Réponse de jeton invalide de Google.");
            var refresh = root.TryGetProperty("refresh_token", out var refreshNode)
                ? refreshNode.GetString() : null;
            var expires = root.TryGetProperty("expires_in", out var expiresNode) ? expiresNode.GetInt32() : 3600;
            return new TokenResponse(access, refresh, expires);
        }
    }

    private async Task<string?> FetchChannelNameAsync(string accessToken, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                "https://www.googleapis.com/youtube/v3/channels?part=snippet&mine=true");
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(text);
            var items = doc.RootElement.GetProperty("items");
            if (items.GetArrayLength() == 0) return null;
            return items[0].GetProperty("snippet").GetProperty("title").GetString();
        }
        catch { return null; }
    }

    private void CacheToken(TokenResponse tokens)
    {
        _cachedAccessToken = tokens.AccessToken;
        _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, tokens.ExpiresIn));
    }

    private void OpenBrowser(string url)
    {
        if (_browserOpener != null)
        {
            _browserOpener(url);
            return;
        }
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
