using System.Net;
using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Client Gemini avec faux HttpMessageHandler : succes, cle invalide (400),
// relance apres 429, blocage de securite, delai, cle jamais dans l'URL.
public sealed class GeminiClientTests
{
    private const string SecretKey = "gemini-secret-67890";

    [Fact]
    public async Task Send_Success_ConcatsParts_HeaderKeyNeverInUrl()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.OK,
                """{"candidates":[{"content":{"parts":[{"text":"Bonjour "},{"text":"monde"}]},"finishReason":"STOP"}]}""")
        }));
        var client = CreateClient(handler);

        var result = await client.SendAsync(Request());

        result.Should().Be("Bonjour monde");
        handler.LastRequest!.Headers.GetValues("x-goog-api-key")
            .Should().ContainSingle().Which.Should().Be(SecretKey);
        handler.LastRequest.RequestUri!.ToString().Should().NotContain(SecretKey);
        handler.LastRequest.RequestUri.ToString()
            .Should().Contain("models/gemini-2.5-flash:generateContent");
        handler.LastBody.Should().Contain("\"systemInstruction\"");
        handler.LastBody.Should().Contain("\"inline_data\"");
        handler.LastBody.Should().Contain("\"mime_type\":\"image/jpeg\"");
        handler.LastBody.Should().Contain("\"responseMimeType\":\"application/json\"");
        handler.LastBody.Should().Contain("\"maxOutputTokens\":2000");
    }

    [Fact]
    public async Task Send_InvalidKey400_ReportsCleanErrorWithoutKey()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.BadRequest,
                """{"error":{"message":"API key not valid. Please pass a valid API key.","status":"INVALID_ARGUMENT"}}""")
        }));
        var client = CreateClient(handler);

        var act = async () => await client.SendAsync(Request());
        var ex = await act.Should().ThrowAsync<AiApiException>();
        ex.Which.Message.Should().Contain("Clé API invalide");
        ex.Which.Message.Should().NotContain(SecretKey);
        handler.LastRequest!.RequestUri!.ToString().Should().NotContain(SecretKey);
    }

    [Fact]
    public async Task Send_RateLimitedThenSuccess_RetriesOnce()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.TooManyRequests, "{}"),
            () => Json(HttpStatusCode.OK,
                """{"candidates":[{"content":{"parts":[{"text":"OK"}]},"finishReason":"STOP"}]}""")
        }));
        var client = CreateClient(handler);

        var result = await client.SendAsync(Request());

        result.Should().Be("OK");
        handler.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task Send_SafetyBlock_ReportsClearMessage()
    {
        var handler = new FakeHandler(new Queue<Func<HttpResponseMessage>>(new[]
        {
            () => Json(HttpStatusCode.OK,
                """{"promptFeedback":{"blockReason":"SAFETY"}}""")
        }));
        var client = CreateClient(handler);

        var act = async () => await client.SendAsync(Request());
        var ex = await act.Should().ThrowAsync<AiApiException>();
        ex.Which.Message.Should().Contain("refusé");
        ex.Which.Message.Should().NotContain(SecretKey);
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
        var client = new GeminiClient(new FakeSecrets(null), new HttpClient(handler));

        var act = async () => await client.SendAsync(Request());
        var ex = await act.Should().ThrowAsync<AiApiException>();
        ex.Which.Message.Should().Contain("non configuré");
        handler.CallCount.Should().Be(0);
    }

    private static AiRequest Request() => new(
        "gemini-2.5-flash", "Systeme", "Analyse ceci.",
        [new AiImageFrame("hello"u8.ToArray(), 1.0)], MaxTokens: 2000);

    private static GeminiClient CreateClient(FakeHandler handler) =>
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
