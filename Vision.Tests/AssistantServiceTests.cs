using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Service assistant : filtrage medical par role, portee, historique isole, demo etiquetee
public sealed class AssistantServiceTests
{
    [Fact]
    public async Task Generate_GoalkeeperCoach_ExcludesMedicalData()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.GkCoachUserId, AiSettingKeys.DemoMode, "true");

        var info = await fixture.Service(UserRole.GoalkeeperCoach, fixture.GkCoachUserId)
            .GenerateAsync(new AssistantRequest(fixture.GoalkeeperId, "axes_amelioration", ""));

        info.Advice.Should().NotBeNull();
        info.Prompt.Should().NotContain("Entorse");
        info.Prompt.Should().NotContain("Risque de blessure");
    }

    [Fact]
    public async Task Generate_Doctor_IncludesMedicalData()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.DoctorUserId, AiSettingKeys.DemoMode, "true");

        var info = await fixture.Service(UserRole.Doctor, fixture.DoctorUserId)
            .GenerateAsync(new AssistantRequest(fixture.GoalkeeperId, "synthese_risque", ""));

        info.Prompt.Should().Contain("Entorse");
    }

    [Fact]
    public async Task Generate_GoalkeeperCoach_CannotAccessStriker()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.GkCoachUserId, AiSettingKeys.DemoMode, "true");

        var act = async () => await fixture.Service(UserRole.GoalkeeperCoach, fixture.GkCoachUserId)
            .GenerateAsync(new AssistantRequest(fixture.StrikerId, "axes_amelioration", ""));
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Generate_PlayerRole_IsRefused()
    {
        await using var fixture = await Fixture.CreateAsync();

        var act = async () => await fixture.Service(UserRole.Player, fixture.PlayerUserId)
            .GenerateAsync(new AssistantRequest(fixture.GoalkeeperId, "axes_amelioration", ""));
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Generate_NotConfigured_ThrowsClearMessage()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Factory.Configured = false;

        var act = async () => await fixture.Service().GenerateAsync(
            new AssistantRequest(fixture.GoalkeeperId, "axes_amelioration", ""));
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("non configuré");
    }

    [Fact]
    public async Task Generate_Demo_IsLabelled()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.AdminUserId, AiSettingKeys.DemoMode, "true");

        var info = await fixture.Service().GenerateAsync(
            new AssistantRequest(fixture.GoalkeeperId, "axes_amelioration", "Que travailler cette semaine ?"));

        info.IsDemo.Should().BeTrue();
        info.Provider.Should().Be("demo");
        info.Advice!.Title.Should().Contain("DÉMONSTRATION");
    }

    [Fact]
    public async Task History_IsIsolatedPerUser_ExceptAdminAndHeadCoach()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.AdminUserId, AiSettingKeys.DemoMode, "true");
        fixture.Settings.Set(fixture.ScoutUserId, AiSettingKeys.DemoMode, "true");

        await fixture.Service().GenerateAsync(new AssistantRequest(fixture.GoalkeeperId, "axes_amelioration", ""));

        var scoutList = await fixture.Service(UserRole.Scout, fixture.ScoutUserId).ListForUserAsync();
        scoutList.Should().BeEmpty();

        var adminList = await fixture.Service().ListForUserAsync();
        adminList.Should().ContainSingle();

        var headList = await fixture.Service(UserRole.HeadCoach, fixture.HeadCoachUserId).ListForUserAsync();
        headList.Should().ContainSingle();
    }

    [Fact]
    public async Task Generate_Squad_RefusedForPosteCoach()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.GkCoachUserId, AiSettingKeys.DemoMode, "true");

        var act = async () => await fixture.Service(UserRole.GoalkeeperCoach, fixture.GkCoachUserId)
            .GenerateAsync(new AssistantRequest(null, "synthese_effectif", ""));
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ===== Fixture =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<VisionDbContext> _factory;
        public FakeAppSettings Settings { get; } = new();
        public FakeAiFactory Factory { get; } = new();
        public Guid AdminUserId { get; } = Guid.NewGuid();
        public Guid DoctorUserId { get; } = Guid.NewGuid();
        public Guid GkCoachUserId { get; } = Guid.NewGuid();
        public Guid ScoutUserId { get; } = Guid.NewGuid();
        public Guid HeadCoachUserId { get; } = Guid.NewGuid();
        public Guid PlayerUserId { get; } = Guid.NewGuid();
        public Guid GoalkeeperId { get; } = Guid.NewGuid();
        public Guid StrikerId { get; } = Guid.NewGuid();

        private Fixture(SqliteConnection connection, IDbContextFactory<VisionDbContext> factory)
        {
            _connection = connection;
            _factory = factory;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<VisionDbContext>().UseSqlite(connection).Options;
            var factory = new TestDbFactory(options);
            var fixture = new Fixture(connection, factory);
            var today = DateTime.Today;

            await using (var db = await factory.CreateDbContextAsync())
            {
                await db.Database.EnsureCreatedAsync();
                db.Users.AddRange(
                    fixture.User(fixture.AdminUserId, "admin", UserRole.Admin),
                    fixture.User(fixture.DoctorUserId, "doc", UserRole.Doctor),
                    fixture.User(fixture.GkCoachUserId, "coach-gk", UserRole.GoalkeeperCoach),
                    fixture.User(fixture.ScoutUserId, "scout", UserRole.Scout),
                    fixture.User(fixture.HeadCoachUserId, "head", UserRole.HeadCoach),
                    fixture.User(fixture.PlayerUserId, "joueur", UserRole.Player));
                var gk = fixture.Player(fixture.GoalkeeperId, "Gardien", "Test", Position.Goalkeeper, today.AddYears(-26));
                gk.Evaluations.Add(new Evaluation
                {
                    Date = today.AddDays(-3),
                    EvaluatorId = fixture.AdminUserId,
                    Scores =
                    [
                        new EvaluationScore { Attribute = AttributeKey.Reflexes, Value = 85 },
                        new EvaluationScore { Attribute = AttributeKey.Handling, Value = 70 },
                        new EvaluationScore { Attribute = AttributeKey.AerialCommand, Value = 65 },
                        new EvaluationScore { Attribute = AttributeKey.Distribution, Value = 60 }
                    ]
                });
                gk.MatchStats.Add(new MatchStat { Date = today.AddDays(-3), MinutesPlayed = 90, Rating = 7 });
                gk.MatchStats.Add(new MatchStat { Date = today.AddDays(-20), MinutesPlayed = 90, Rating = 6 });
                gk.Injuries.Add(new Injury
                {
                    Type = "Entorse", BodyPart = "cheville", Severity = InjurySeverity.Moderate,
                    StartDate = today.AddDays(-10)
                });
                db.Players.AddRange(gk,
                    fixture.Player(fixture.StrikerId, "Attaquant", "Test", Position.Striker, today.AddYears(-24)));
                await db.SaveChangesAsync();
            }

            fixture.Settings.Set(fixture.AdminUserId, AiSettingKeys.PrivacyKey(AiProvider.Anthropic), "true");
            return fixture;
        }

        private User User(Guid id, string username, UserRole role) => new()
        {
            Id = id, Username = username, DisplayName = username, Role = role, IsActive = true
        };

        private Player Player(Guid id, string first, string last, Position position, DateTime dob) => new()
        {
            Id = id, FirstName = first, LastName = last, PrimaryPosition = position, DateOfBirth = dob
        };

        public AssistantService Service(UserRole role = UserRole.Admin, Guid? userId = null)
        {
            var id = userId ?? AdminUserId;
            var user = new User { Id = id, Username = "test", DisplayName = "Test", Role = role, IsActive = true };
            Factory.Bind(Settings, id);
            return new AssistantService(_factory, new FakeCurrentUser(user), new ScoringEngine(),
                new FakeSettingsService(), Factory, new DemoAiClient(), Settings, new FakeAudit());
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

    private sealed class FakeAiFactory : IAiClientFactory
    {
        private FakeAppSettings? _settings;
        private Guid _userId;
        public bool Configured { get; set; } = true;

        public void Bind(FakeAppSettings settings, Guid userId)
        {
            _settings = settings;
            _userId = userId;
        }

        public IAiClient GetClient(AiProvider provider) => new FakeAiClient();
        public string SecretKeyFor(AiProvider provider) => provider == AiProvider.Gemini
            ? SecretKeys.GeminiApiKey : SecretKeys.AnthropicApiKey;
        public Task<bool> IsConfiguredAsync(AiProvider provider, CancellationToken ct = default) =>
            Task.FromResult(Configured);
        public Task<string> GetModelAsync(AiProvider provider, CancellationToken ct = default) =>
            Task.FromResult(AiSettingKeys.DefaultModelFor(provider));

        public async Task<bool> PrivacyAcceptedAsync(AiProvider provider, CancellationToken ct = default)
        {
            if (_settings == null) return false;
            if (await _settings.GetAsync(_userId, AiSettingKeys.PrivacyKey(provider), ct) == "true") return true;
            return provider == AiProvider.Anthropic &&
                   await _settings.GetAsync(_userId, AiSettingKeys.PrivacyAccepted, ct) == "true";
        }

        public Task<AiProviderSelection?> ResolveAsync(CancellationToken ct = default) =>
            Task.FromResult(Configured
                ? new AiProviderSelection(AiProvider.Anthropic, new FakeAiClient(), null, null)
                : null);
    }

    private sealed class FakeAiClient : IAiClient
    {
        public Task<string> SendAsync(AiRequest request, CancellationToken ct = default) =>
            Task.FromResult("""{"title":"Conseil","summary":"Résumé","recommendations":[{"title":"Axe","detail":"Détail","priority":"haute"}],"cautions":["Vigilance"]}""");
        public Task<string> TestAsync(string model, CancellationToken ct = default) => Task.FromResult("OK");
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public Task<ScoringConfig> GetConfigAsync() => Task.FromResult(DefaultScoringConfig.Create());
        public Task SaveConfigAsync(ScoringConfig config) => Task.CompletedTask;
        public Task ResetToDefaultAsync() => Task.CompletedTask;
    }

    private sealed class FakeAppSettings : IAppSettingService
    {
        private readonly Dictionary<(Guid, string), string?> _values = [];
        public void Set(Guid userId, string key, string? value) => _values[(userId, key)] = value;
        public Task<string?> GetAsync(Guid userId, string key, CancellationToken ct = default) =>
            Task.FromResult(_values.TryGetValue((userId, key), out var value) ? value : null);
        public Task SetAsync(Guid userId, string key, string value, CancellationToken ct = default)
        {
            _values[(userId, key)] = value;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAudit : IAuditLogService
    {
        public Task LogAsync(Guid userId, string action, string entityType, string? entityId = null) =>
            Task.CompletedTask;
    }

    private sealed class FakeCurrentUser(User user) : ICurrentUserContext
    {
        private readonly PermissionService _permissions = new();
        public User? CurrentUser => user;
        public bool IsAuthenticated => true;
        public Guid UserId => user.Id;
        public UserRole Role => user.Role;
        public Guid? PlayerId => user.PlayerId;
        public bool Can(Permission permission) => _permissions.Can(user.Role, permission);
        public IReadOnlySet<Position> AllowedPositions() => _permissions.AllowedPositions(user.Role);
        public event EventHandler? Changed { add { } remove { } }
        public void SetUser(User? value) { }
    }
}
