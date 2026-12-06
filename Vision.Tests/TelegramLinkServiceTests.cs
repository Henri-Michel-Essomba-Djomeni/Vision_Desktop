using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Services;

namespace Vision.Tests;

// Liaison Telegram : code valide, code expire, mauvais code
public sealed class TelegramLinkServiceTests
{
    [Fact]
    public async Task Valid_code_links_chat_and_confirms()
    {
        await using var fixture = await Fixture.CreateAsync();
        var now = new DateTime(2026, 1, 1, 10, 0, 0);
        var service = fixture.CreateService(() => now);

        var code = await service.CreateCodeAsync(fixture.UserId);
        fixture.Bot.Updates =
        [
            new TelegramUpdate(100, "42", $"/start {code.Code}", "joueur")
        ];

        var status = await service.PollAsync(fixture.UserId, code.Code);

        status.State.Should().Be(TelegramLinkState.Linked);
        (await fixture.GetChatIdAsync()).Should().Be("42");
        fixture.Bot.Sent.Should().Contain(("42", "Compte lié"));
        fixture.Audit.Entries.Should().Contain(e => e.Action == "LinkTelegram");
    }

    [Fact]
    public async Task Expired_code_is_refused()
    {
        await using var fixture = await Fixture.CreateAsync();
        var now = new DateTime(2026, 1, 1, 10, 0, 0);
        var service = fixture.CreateService(() => now);

        var code = await service.CreateCodeAsync(fixture.UserId);
        now = now.AddMinutes(11);

        var status = await service.PollAsync(fixture.UserId, code.Code);

        status.State.Should().Be(TelegramLinkState.Expired);
        (await fixture.GetChatIdAsync()).Should().BeNull();
    }

    [Fact]
    public async Task Unknown_code_is_refused()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = fixture.CreateService(() => new DateTime(2026, 1, 1, 10, 0, 0));

        await service.CreateCodeAsync(fixture.UserId);

        var status = await service.PollAsync(fixture.UserId, "ZZZZZZ");

        status.State.Should().Be(TelegramLinkState.InvalidCode);
        (await fixture.GetChatIdAsync()).Should().BeNull();
    }

    [Fact]
    public async Task Wrong_code_in_update_keeps_waiting()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = fixture.CreateService(() => new DateTime(2026, 1, 1, 10, 0, 0));

        var code = await service.CreateCodeAsync(fixture.UserId);
        fixture.Bot.Updates =
        [
            new TelegramUpdate(200, "42", "/start ZZZZZZ", "joueur")
        ];

        var status = await service.PollAsync(fixture.UserId, code.Code);

        status.State.Should().Be(TelegramLinkState.Pending);
        (await fixture.GetChatIdAsync()).Should().BeNull();
    }

    [Fact]
    public async Task Unlink_removes_the_chat_id()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedChatIdAsync("42");
        var service = fixture.CreateService(() => new DateTime(2026, 1, 1, 10, 0, 0));

        await service.UnlinkAsync(fixture.UserId);

        (await fixture.GetChatIdAsync()).Should().BeNull();
        fixture.Audit.Entries.Should().Contain(e => e.Action == "UnlinkTelegram");
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<VisionDbContext> _factory;
        public Guid UserId { get; }
        public FakeTelegramBotClient Bot { get; } = new();
        public FakeAuditLogService Audit { get; } = new();

        private Fixture(SqliteConnection connection, IDbContextFactory<VisionDbContext> factory, Guid userId)
        {
            _connection = connection;
            _factory = factory;
            UserId = userId;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<VisionDbContext>().UseSqlite(connection).Options;
            var factory = new TestDbFactory(options);

            var userId = Guid.NewGuid();
            await using (var db = await factory.CreateDbContextAsync())
            {
                await db.Database.EnsureCreatedAsync();
                db.Users.Add(new User
                {
                    Id = userId,
                    Username = "admin",
                    DisplayName = "Admin Test",
                    Role = UserRole.Admin,
                    IsActive = true
                });
                await db.SaveChangesAsync();
            }

            return new Fixture(connection, factory, userId);
        }

        public TelegramLinkService CreateService(Func<DateTime> clock) =>
            new(Bot, _factory, new FakeCurrentUser(BuildUser()), Audit, clock);

        private User BuildUser() => new()
        {
            Id = UserId,
            Username = "admin",
            DisplayName = "Admin Test",
            Role = UserRole.Admin,
            IsActive = true
        };

        public async Task<string?> GetChatIdAsync()
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Users.Where(u => u.Id == UserId)
                .Select(u => u.TelegramChatId)
                .FirstAsync();
        }

        public async Task SeedChatIdAsync(string chatId)
        {
            await using var db = await _factory.CreateDbContextAsync();
            var user = await db.Users.FirstAsync(u => u.Id == UserId);
            user.TelegramChatId = chatId;
            await db.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync() => await _connection.DisposeAsync();
    }

    private sealed class TestDbFactory : IDbContextFactory<VisionDbContext>
    {
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory(DbContextOptions<VisionDbContext> options) => _options = options;
        public VisionDbContext CreateDbContext() => new(_options);
        public Task<VisionDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class FakeTelegramBotClient : ITelegramBotClient
    {
        public List<(string ChatId, string Text)> Sent { get; } = [];
        public IReadOnlyList<TelegramUpdate> Updates { get; set; } = [];

        public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<TelegramBotInfo> GetMeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new TelegramBotInfo("1", "Vision", "vision_bot"));
        public Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long offset,
            CancellationToken cancellationToken = default) => Task.FromResult(Updates);
        public Task SendMessageAsync(string chatId, string text, CancellationToken cancellationToken = default)
        {
            Sent.Add((chatId, text));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAuditLogService : IAuditLogService
    {
        public List<(Guid UserId, string Action, string EntityType, string? EntityId)> Entries { get; } = [];
        public Task LogAsync(Guid userId, string action, string entityType, string? entityId = null)
        {
            Entries.Add((userId, action, entityType, entityId));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCurrentUser : ICurrentUserContext
    {
        private readonly PermissionService _permissions = new();
        public FakeCurrentUser(User user) => CurrentUser = user;
        public User? CurrentUser { get; private set; }
        public bool IsAuthenticated => CurrentUser != null;
        public Guid UserId => CurrentUser?.Id ?? Guid.Empty;
        public UserRole Role => CurrentUser?.Role ?? UserRole.Scout;
        public Guid? PlayerId => CurrentUser?.PlayerId;
        public bool Can(Permission permission) => CurrentUser != null && _permissions.Can(CurrentUser.Role, permission);
        public IReadOnlySet<Position> AllowedPositions() =>
            CurrentUser != null ? _permissions.AllowedPositions(CurrentUser.Role) : new HashSet<Position>();
        public event EventHandler? Changed;
        public void SetUser(User? user) { CurrentUser = user; Changed?.Invoke(this, EventArgs.Empty); }
    }
}
