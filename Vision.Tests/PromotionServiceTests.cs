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

// Generation du pack et de la vitrine dans un dossier temporaire,
// refus sans consentement, permissions par role, suppression complete.
public sealed class PromotionServiceTests
{
    [Fact]
    public async Task GeneratePack_CreatesClipsCardAndTexts()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true);

        var result = await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "",
            SocialPlatform.Pack, PublicationAuthorized: true, PlayerCardPng: [1, 2, 3]));

        result.Post.Status.Should().Be(SocialPostStatus.Ready);
        result.OutputPath.Should().StartWith(fixture.PromotionRoot);
        Directory.Exists(result.OutputPath).Should().BeTrue();
        Directory.GetFiles(Path.Combine(result.OutputPath, "clips")).Should().ContainSingle();
        File.Exists(Path.Combine(result.OutputPath, "carte-joueur.png")).Should().BeTrue();
        var legend = await File.ReadAllTextAsync(Path.Combine(result.OutputPath, "legende.txt"));
        legend.Should().Contain("Lina Dupont").And.Contain("#Football");
        File.Exists(Path.Combine(result.OutputPath, "hashtags.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task GenerateShowcase_CreatesAutonomousHtmlWithoutExternalScript()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true);

        var result = await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "Ma légende",
            SocialPlatform.Showcase, PublicationAuthorized: true, PlayerCardPng: [9]));

        var htmlPath = Path.Combine(result.OutputPath, "index.html");
        File.Exists(htmlPath).Should().BeTrue();
        var html = await File.ReadAllTextAsync(htmlPath);
        html.Should().Contain("<video").And.Contain("<svg").And.Contain("Lina Dupont");
        html.Should().NotContain("<script");
        html.Should().NotContain("http://").And.NotContain("https://");
        result.Post.Platform.Should().Be(SocialPlatform.Showcase);
    }

    [Fact]
    public async Task Generate_RefusedWithoutConsent_NoFolderCreated()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: false);

        var act = async () => await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "",
            SocialPlatform.Pack, PublicationAuthorized: true));

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("consentement");
        Directory.GetDirectories(fixture.PromotionRoot).Should().BeEmpty();
    }

    [Fact]
    public async Task Generate_RefusedWithoutPublicationAuthorization()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true);

        var act = async () => await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "",
            SocialPlatform.Pack, PublicationAuthorized: false));

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("autorisation de publier");
    }

    [Fact]
    public async Task Permissions_GoalkeeperCoachDoctorAndPlayerAreRefused()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true);
        var request = new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "", SocialPlatform.Pack, PublicationAuthorized: true);

        var coachAct = async () => await fixture.Service(UserRole.GoalkeeperCoach, fixture.GkCoachUserId)
            .GenerateAsync(request);
        await coachAct.Should().ThrowAsync<UnauthorizedAccessException>();

        var doctorAct = async () => await fixture.Service(UserRole.Doctor, fixture.DoctorUserId)
            .GenerateAsync(request);
        await doctorAct.Should().ThrowAsync<UnauthorizedAccessException>();

        var playerAct = async () => await fixture.Service(UserRole.Player, fixture.PlayerUserId)
            .GenerateAsync(request);
        await playerAct.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Delete_RemovesRowAndGeneratedFolder()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true);
        var result = await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "", SocialPlatform.Pack, PublicationAuthorized: true));

        await fixture.Service().DeleteAsync(result.Post.Id);

        Directory.Exists(result.OutputPath).Should().BeFalse();
        (await fixture.PostCountAsync()).Should().Be(0);
        Directory.Exists(fixture.MediaRoot).Should().BeTrue("le clip source n'est pas touche");
    }

    [Fact]
    public async Task ImproveCaption_UsesAiWithoutName_OrDeterministicFallback()
    {
        await using var fixture = await Fixture.CreateAsync();

        var improved = await fixture.Service().ImproveCaptionAsync(fixture.PlayerId);
        improved.Should().StartWith("Lina Dupont").And.Contain("Légende améliorée par l'IA");

        fixture.Factory.Configured = false;
        var act = async () => await fixture.Service().ImproveCaptionAsync(fixture.PlayerId);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("non configuré");
    }

    [Fact]
    public async Task GenerateYouTube_Success_RecordsPublicUrl()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true);

        var result = await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "Légende YouTube",
            SocialPlatform.YouTube, PublicationAuthorized: true, PrivacyStatus: "unlisted"));

        result.Post.Platform.Should().Be(SocialPlatform.YouTube);
        result.Post.Status.Should().Be(SocialPostStatus.Published);
        result.Post.ExternalUrl.Should().Be("https://www.youtube.com/watch?v=vidYouTube");
        fixture.Upload.LastRequest!.PrivacyStatus.Should().Be("unlisted");
    }

    [Fact]
    public async Task GenerateYouTube_RefusedWhenNotConnected()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Auth.Connected = false;
        var clipId = await fixture.SeedClipAsync(consent: true);

        var act = async () => await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [clipId], "", SocialPlatform.YouTube, PublicationAuthorized: true));
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("pas connecté");
    }

    [Fact]
    public async Task GenerateYouTube_RefusedWithMultipleClips()
    {
        await using var fixture = await Fixture.CreateAsync();
        var first = await fixture.SeedClipAsync(consent: true);
        var second = await fixture.SeedClipAsync(consent: true);

        var act = async () => await fixture.Service().GenerateAsync(new PromotionGenerateRequest(
            fixture.PlayerId, [first, second], "", SocialPlatform.YouTube, PublicationAuthorized: true));
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("une seule vidéo");
    }

    // ===== Fixture =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<VisionDbContext> _factory;
        public string TempDir { get; } = Path.Combine(Path.GetTempPath(), $"vision-promo-{Guid.NewGuid():N}");
        public string MediaRoot => Path.Combine(TempDir, "media");
        public string PromotionRoot => Path.Combine(TempDir, "promotion");
        public FakeAppSettings Settings { get; } = new();
        public FakeAiFactory Factory { get; } = new();
        public FakeYouTubeAuth Auth { get; } = new();
        public FakeYouTubeUpload Upload { get; } = new();
        public Guid AdminUserId { get; } = Guid.NewGuid();
        public Guid DoctorUserId { get; } = Guid.NewGuid();
        public Guid GkCoachUserId { get; } = Guid.NewGuid();
        public Guid PlayerUserId { get; } = Guid.NewGuid();
        public Guid PlayerId { get; } = Guid.NewGuid();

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
            Directory.CreateDirectory(fixture.MediaRoot);
            Directory.CreateDirectory(fixture.PromotionRoot);

            await using (var db = await factory.CreateDbContextAsync())
            {
                await db.Database.EnsureCreatedAsync();
                db.Users.AddRange(
                    fixture.User(fixture.AdminUserId, "admin", UserRole.Admin),
                    fixture.User(fixture.DoctorUserId, "doc", UserRole.Doctor),
                    fixture.User(fixture.GkCoachUserId, "coach-gk", UserRole.GoalkeeperCoach),
                    fixture.User(fixture.PlayerUserId, "joueur", UserRole.Player));
                db.Players.Add(new Player
                {
                    Id = fixture.PlayerId, FirstName = "Lina", LastName = "Dupont",
                    PrimaryPosition = Position.Winger, DateOfBirth = new DateTime(2007, 5, 12)
                });
                await db.SaveChangesAsync();
            }
            fixture.Settings.Set(fixture.AdminUserId, AiSettingKeys.PrivacyKey(AiProvider.Anthropic), "true");
            return fixture;
        }

        private User User(Guid id, string username, UserRole role) => new()
        {
            Id = id, Username = username, DisplayName = username, Role = role, IsActive = true
        };

        public async Task<Guid> SeedClipAsync(bool consent)
        {
            var clipId = Guid.NewGuid();
            var filePath = Path.Combine(MediaRoot, clipId + ".mp4");
            await File.WriteAllBytesAsync(filePath, [1, 2, 3, 4]);
            await using var db = await _factory.CreateDbContextAsync();
            db.VideoClips.Add(new VideoClip
            {
                Id = clipId, PlayerId = PlayerId, Title = "Match aller",
                FilePath = filePath, DurationSec = 95, RecordedAt = DateTime.Today,
                UploadedById = AdminUserId, ConsentConfirmed = consent
            });
            await db.SaveChangesAsync();
            return clipId;
        }

        public PromotionService Service(UserRole role = UserRole.Admin, Guid? userId = null)
        {
            var id = userId ?? AdminUserId;
            var user = new User { Id = id, Username = "test", DisplayName = "Test", Role = role, IsActive = true };
            Factory.Bind(Settings, id);
            return new PromotionService(_factory, new FakeCurrentUser(user),
                new FakePlayerService(Profile()), Factory, new DemoAiClient(),
                Settings, new FakeAudit(), Auth, Upload, PromotionRoot);
        }

        public PlayerProfileData Profile() => new()
        {
            Player = new Player
            {
                Id = PlayerId, FirstName = "Lina", LastName = "Dupont",
                PrimaryPosition = Position.Winger, DateOfBirth = new DateTime(2007, 5, 12)
            },
            ClubName = "Lyon",
            Attributes = new Dictionary<AttributeKey, double>
            {
                [AttributeKey.Pace] = 88, [AttributeKey.Dribbling] = 85, [AttributeKey.Crossing] = 70
            },
            Score = new ScoreResult
            {
                CurrentAbility = 74, Potential = 86, Performance = 71, TalentScore = 78,
                Archetype = "Ailière percutante",
                Strengths =
                [
                    new AttributeDelta(AttributeKey.Pace, 88, 20),
                    new AttributeDelta(AttributeKey.Dribbling, 85, 18)
                ]
            }
        };

        public async Task<int> PostCountAsync()
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.SocialPosts.CountAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await _connection.DisposeAsync();
            try { Directory.Delete(TempDir, recursive: true); } catch { /* nettoyage au mieux */ }
        }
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
            return await _settings.GetAsync(_userId, AiSettingKeys.PrivacyKey(provider), ct) == "true" ||
                   (provider == AiProvider.Anthropic &&
                    await _settings.GetAsync(_userId, AiSettingKeys.PrivacyAccepted, ct) == "true");
        }

        public Task<AiProviderSelection?> ResolveAsync(CancellationToken ct = default) =>
            Task.FromResult(Configured
                ? new AiProviderSelection(AiProvider.Anthropic, new FakeAiClient(), null, null)
                : null);
    }

    private sealed class FakeAiClient : IAiClient
    {
        public string LastUserText { get; private set; } = "";
        public Task<string> SendAsync(AiRequest request, CancellationToken ct = default)
        {
            LastUserText = request.UserText;
            return Task.FromResult("Légende améliorée par l'IA, sobre et factuelle.");
        }
        public Task<string> TestAsync(string model, CancellationToken ct = default) => Task.FromResult("OK");
    }

    private sealed class FakePlayerService(PlayerProfileData profile) : IPlayerService
    {
        public Task<IReadOnlyList<PlayerListItem>> GetListAsync(PlayerFilter filter) =>
            Task.FromResult<IReadOnlyList<PlayerListItem>>([]);
        public Task<Player?> GetByIdAsync(Guid id) => Task.FromResult<Player?>(profile.Player);
        public Task<PlayerProfileData?> GetProfileAsync(Guid id) => Task.FromResult<PlayerProfileData?>(profile);
        public Task<Player> CreateAsync(Player player) => Task.FromResult(player);
        public Task UpdateAsync(Player player) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id) => Task.CompletedTask;
        public Task<PlayerScoringInput> BuildScoringInputAsync(Guid playerId, DateTime asOf) =>
            Task.FromResult(new PlayerScoringInput { AsOf = asOf });
        public Task<IReadOnlyList<Club>> GetClubsAsync() => Task.FromResult<IReadOnlyList<Club>>([]);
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

    private sealed class FakeYouTubeAuth : IYouTubeAuthService
    {
        public bool Connected { get; set; } = true;
        public Task<bool> IsConfiguredAsync(CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> IsConnectedAsync(CancellationToken ct = default) => Task.FromResult(Connected);
        public Task<string?> GetChannelNameAsync(CancellationToken ct = default) =>
            Task.FromResult<string?>("Chaîne Test");
        public Task<string> ConnectAsync(IProgress<string>? steps = null, CancellationToken ct = default) =>
            Task.FromResult("Chaîne Test");
        public Task DisconnectAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<string> GetAccessTokenAsync(bool forceRefresh = false, CancellationToken ct = default) =>
            Task.FromResult("token-factice");
    }

    private sealed class FakeYouTubeUpload : IYouTubeUploadService
    {
        public YouTubeUploadRequest? LastRequest { get; private set; }
        public Task<YouTubeUploadResult> UploadAsync(YouTubeUploadRequest request,
            IProgress<double>? progress = null, CancellationToken ct = default)
        {
            LastRequest = request;
            progress?.Report(100);
            return Task.FromResult(new YouTubeUploadResult("vidYouTube", "https://www.youtube.com/watch?v=vidYouTube"));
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
