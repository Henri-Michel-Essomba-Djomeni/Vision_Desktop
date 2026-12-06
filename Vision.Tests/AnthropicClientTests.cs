using System.Net;
using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Client Anthropic avec HttpMessageHandler factice : succes, erreurs,
// relance apres 429, delai depasse, et cle API absente de tous les messages.
public sealed class AnthropicClientTests
{
    private const string SecretKey = "sk-test-secret-12345";

    [Fact]
    public async Task Send_Success_ConcatenatesTextBlocks_AndSendsHeadersAndBody()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.OK,
                """{"content":[{"type":"text","text":"Bonjour"},{"type":"text","text":" monde"}]}""")
        }));
        var client = CreateClient(handler);

        var result = await client.SendAsync(Request());

        result.Should().Be("Bonjour monde");
        handler.LastRequest!.Headers.GetValues("x-api-key").Should().ContainSingle().Which.Should().Be(SecretKey);
        handler.LastRequest.Headers.GetValues("anthropic-version").Should().ContainSingle().Which.Should().Be("2023-06-01");
        handler.LastBody.Should().Contain("\"max_tokens\":2000");
        handler.LastBody.Should().Contain("\"media_type\":\"image/jpeg\"");
        handler.LastBody.Should().Contain("aGVsbG8=");
    }

    [Fact]
    public async Task Send_Unauthorized_ReportsCleanErrorWithoutKey()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.Unauthorized, "{\"error\":\"bad key " + SecretKey + "\"}")
        }));
        var client = CreateClient(handler);

        var act = async () => await client.SendAsync(Request());
        var ex = await act.Should().ThrowAsync<AiApiException>();
        ex.Which.Message.Should().Contain("Clé API invalide");
        ex.Which.Message.Should().NotContain(SecretKey);
    }

    [Fact]
    public async Task Send_RateLimitedThenSuccess_RetriesOnce()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.TooManyRequests, "{}"),
            () => Json(HttpStatusCode.OK, """{"content":[{"type":"text","text":"OK"}]}""")
        }));
        var client = CreateClient(handler);

        var result = await client.SendAsync(Request());

        result.Should().Be("OK");
        handler.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task Send_Timeout_ReportsCleanErrorWithoutKey()
    {
        Func<HttpResponseMessage> timeout = () => throw new TaskCanceledException("timeout");
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[] { timeout, timeout }));
        var client = CreateClient(handler);

        var act = async () => await client.SendAsync(Request());
        var ex = await act.Should().ThrowAsync<AiApiException>();
        ex.Which.Message.Should().Contain("Délai dépassé");
        ex.Which.Message.Should().NotContain(SecretKey);
    }

    [Fact]
    public async Task Send_MissingKey_IsRejectedBeforeAnyCall()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>());
        var client = new AnthropicClient(new FakeSecrets(null), new HttpClient(handler));

        var act = async () => await client.SendAsync(Request());
        var ex = await act.Should().ThrowAsync<AiApiException>();
        ex.Which.Message.Should().Contain("non configuré");
        handler.CallCount.Should().Be(0);
    }

    private static AiRequest Request() => new(
        "claude-sonnet-5-5", "Systeme", "Analyse ceci.",
        [new AiImageFrame("hello"u8.ToArray(), 1.0)], MaxTokens: 2000);

    private static AnthropicClient CreateClient(FakeHandler handler) =>
        new(new FakeSecrets(SecretKey), new HttpClient(handler));

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body) };

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _responses;
        public HttpRequestMessage? LastRequest { get; private set; }
        public string LastBody { get; private set; } = "";
        public int CallCount { get; private set; }

        public FakeHandler(Queue<Func<HttpResponseMessage>> responses) => _responses = responses;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequest = request;
            LastBody = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return _responses.Dequeue()();
        }
    }

    private sealed class FakeSecrets(string? key) : ISecretStore
    {
        public Task<string?> GetAsync(string keyName, CancellationToken cancellationToken = default) =>
            Task.FromResult(key);
        public Task SetAsync(string keyName, string value, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task RemoveAsync(string keyName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<bool> ContainsAsync(string keyName, CancellationToken cancellationToken = default) =>
            Task.FromResult(!string.IsNullOrEmpty(key));
    }
}
