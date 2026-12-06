using System.Net;
using System.Net.Http;
using System.Threading;
using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Domain.Enums;
using Vision.Infrastructure.Services;
using Vision.Infrastructure.Services.Channels;

namespace Vision.Tests;

// Verifie le client Telegram via un HttpMessageHandler factice :
// succes, 401, delai depasse, et absence totale du jeton dans les erreurs.
public sealed class TelegramChannelTests
{
    private const string Token = "123456:AAsecretToken";

    [Fact]
    public async Task SendMessage_succeeds_when_api_returns_ok()
    {
        var client = CreateClient((_, _) => Json(HttpStatusCode.OK, "{\"ok\":true,\"result\":{}}"));

        var act = async () => await client.SendMessageAsync("42", "Bonjour");

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task SendMessage_reports_invalid_token_without_leaking_it()
    {
        var client = CreateClient((_, _) =>
            Json(HttpStatusCode.Unauthorized, "{\"ok\":false,\"description\":\"Unauthorized\"}"));

        var act = async () => await client.SendMessageAsync("42", "Bonjour");

        var exception = await act.Should().ThrowAsync<TelegramApiException>();
        exception.Which.Message.Should().Contain("invalide");
        exception.Which.Message.Should().NotContain(Token);
        exception.Which.Message.Should().NotContain("AAsecretToken");
    }

    [Fact]
    public async Task SendMessage_reports_timeout_without_leaking_the_token()
    {
        var client = CreateClient((_, _) => throw new TaskCanceledException("timeout simule"));

        var act = async () => await client.SendMessageAsync("42", "Bonjour");

        var exception = await act.Should().ThrowAsync<TelegramApiException>();
        exception.Which.Message.Should().Contain("Délai dépassé");
        exception.Which.Message.Should().NotContain(Token);
        exception.Which.Message.Should().NotContain("AAsecretToken");
    }

    [Fact]
    public async Task Channel_returns_failure_and_redacts_the_token_in_error()
    {
        var bot = new ThrowingBotClient($"Echec bot{Token} refusé");
        var channel = new TelegramChannel(bot);

        var result = await channel.SendAsync(new NotificationChannelMessage("Titre", "Corps", "42"));

        result.Success.Should().BeFalse();
        result.Error.Should().NotBeNull();
        result.Error.Should().NotContain(Token);
        result.Error.Should().NotContain("AAsecretToken");
    }

    [Fact]
    public async Task Channel_succeeds_when_bot_accepts_the_message()
    {
        var bot = new RecordingBotClient();
        var channel = new TelegramChannel(bot);

        var result = await channel.SendAsync(new NotificationChannelMessage("Titre", "Corps", "42"));

        result.Success.Should().BeTrue();
        channel.Channel.Should().Be(NotificationChannel.Telegram);
        bot.Sent.Should().ContainSingle()
            .Which.Should().Be(("42", "Titre\n\nCorps"));
    }

    [Fact]
    public async Task Channel_fails_when_player_has_no_chat_id()
    {
        var channel = new TelegramChannel(new RecordingBotClient());

        var result = await channel.SendAsync(new NotificationChannelMessage("Titre", "Corps", null));

        result.Success.Should().BeFalse();
        result.Error.Should().Contain("pas lié");
    }

    private static TelegramBotClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
    {
        var secrets = new InMemorySecretStore();
        secrets.SetAsync(SecretKeys.TelegramBotToken, Token).GetAwaiter().GetResult();
        var http = new HttpClient(new FakeHttpMessageHandler(responder)) { Timeout = TimeSpan.FromSeconds(10) };
        return new TelegramBotClient(secrets, http);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body) };

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> _responder;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
            => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(_responder(request, cancellationToken));
    }

    private sealed class InMemorySecretStore : ISecretStore
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
        public Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);
        public Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
        {
            _values[key] = value;
            return Task.CompletedTask;
        }
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            _values.Remove(key);
            return Task.CompletedTask;
        }
        public Task<bool> ContainsAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(_values.ContainsKey(key));
    }

    private sealed class RecordingBotClient : ITelegramBotClient
    {
        public List<(string ChatId, string Text)> Sent { get; } = [];
        public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<TelegramBotInfo> GetMeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new TelegramBotInfo("1", "Bot", "vision_bot"));
        public Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long offset,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TelegramUpdate>>([]);
        public Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default)
        {
            Sent.Add((chatId, text));
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingBotClient : ITelegramBotClient
    {
        private readonly string _message;
        public ThrowingBotClient(string message) => _message = message;
        public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<TelegramBotInfo> GetMeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new TelegramBotInfo("1", "Bot", "vision_bot"));
        public Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long offset,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TelegramUpdate>>([]);
        public Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default)
            => throw new TelegramApiException(_message);
    }
}
