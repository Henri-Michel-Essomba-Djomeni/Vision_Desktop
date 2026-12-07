using System.Net;
using System.Text.Json;
using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Envoi resumable avec faux HttpMessageHandler : succes, 401 rafraichi,
// quota depasse, annulation, titre tronque, aucun secret dans les URLs.
public sealed class YouTubeUploadTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"vision-upload-{Guid.NewGuid():N}.mp4");

    public YouTubeUploadTests() => File.WriteAllBytes(_file, Enumerable.Range(0, 100).Select(i => (byte)i).ToArray());
    public void Dispose() { try { File.Delete(_file); } catch { /* nettoyage */ } }

    private static HttpResponseMessage Json(HttpStatusCode status, string body, string? location = null)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
        if (location != null) response.Headers.Location = new Uri(location);
        return response;
    }

    [Fact]
    public async Task Upload_Success_InitiateThenChunk()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.OK, "", "https://upload.example/session-1"),
            () => Json(HttpStatusCode.OK, """{"id":"vid123"}""")
        }));
        var auth = new FakeAuth();
        var service = new YouTubeUploadService(auth, new HttpClient(handler));

        var result = await service.UploadAsync(new YouTubeUploadRequest(
            _file, new string('T', 150), "Description test", "private"));

        result.VideoId.Should().Be("vid123");
        result.VideoUrl.Should().Be("https://www.youtube.com/watch?v=vid123");
        handler.Requests.Should().HaveCount(2);
        var initiate = handler.Requests[0];
        initiate.Uri.Should().Contain("uploadType=resumable");
        initiate.Uri.Should().NotContain("secret-token");
        initiate.Authorization.Should().Be("Bearer token-1");
        using var doc = JsonDocument.Parse(initiate.Body);
        doc.RootElement.GetProperty("snippet").GetProperty("title").GetString()
            .Should().HaveLength(100);
        doc.RootElement.GetProperty("status").GetProperty("privacyStatus").GetString()
            .Should().Be("private");
    }

    [Fact]
    public async Task Upload_UnauthorizedAtInitiate_RefreshesTokenOnce()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.Unauthorized, "{}"),
            () => Json(HttpStatusCode.OK, "", "https://upload.example/session-2"),
            () => Json(HttpStatusCode.OK, """{"id":"vid999"}""")
        }));
        var auth = new FakeAuth();
        var service = new YouTubeUploadService(auth, new HttpClient(handler));

        var result = await service.UploadAsync(new YouTubeUploadRequest(_file, "Titre", "Desc", "unlisted"));

        result.VideoId.Should().Be("vid999");
        auth.ForceRefreshCalls.Should().Be(1);
        handler.Requests[1].Authorization.Should().Be("Bearer token-2");
    }

    [Fact]
    public async Task Upload_QuotaExceeded_ReportsCleanMessageWithoutToken()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.Forbidden,
                """{"error":{"errors":[{"reason":"quotaExceeded","message":"quota token-1"}]}}""")
        }));
        var service = new YouTubeUploadService(new FakeAuth(), new HttpClient(handler));

        var act = async () => await service.UploadAsync(new YouTubeUploadRequest(_file, "T", "D", "private"));
        var ex = await act.Should().ThrowAsync<YouTubeApiException>();
        ex.Which.Message.Should().Contain("Quota");
        ex.Which.Message.Should().NotContain("token-1");
    }

    [Fact]
    public async Task Upload_PreCancelled_DoesNotCallHandler()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>());
        var service = new YouTubeUploadService(new FakeAuth(), new HttpClient(handler));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.UploadAsync(
            new YouTubeUploadRequest(_file, "T", "D", "private"), cancellationToken: cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        handler.CallCount.Should().Be(0);
    }

    private sealed record CapturedRequest(string Uri, string? Authorization, string Body);

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _responses;
        public List<CapturedRequest> Requests { get; } = [];
        public int CallCount => Requests.Count;

        public FakeHandler(Queue<Func<HttpResponseMessage>> responses) => _responses = responses;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new CapturedRequest(
                request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(),
                body));
            return _responses.Dequeue()();
        }
    }

    private sealed class FakeAuth : IYouTubeAuthService
    {
        private int _counter;
        public int ForceRefreshCalls { get; private set; }
        public Task<bool> IsConfiguredAsync(CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> IsConnectedAsync(CancellationToken ct = default) => Task.FromResult(true);
        public Task<string?> GetChannelNameAsync(CancellationToken ct = default) =>
            Task.FromResult<string?>("Chaîne Test");
        public Task<string> ConnectAsync(IProgress<string>? steps = null, CancellationToken ct = default) =>
            Task.FromResult("Chaîne Test");
        public Task DisconnectAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<string> GetAccessTokenAsync(bool forceRefresh = false, CancellationToken ct = default)
        {
            if (forceRefresh) ForceRefreshCalls++;
            _counter++;
            return Task.FromResult($"token-{_counter}");
        }
    }
}
