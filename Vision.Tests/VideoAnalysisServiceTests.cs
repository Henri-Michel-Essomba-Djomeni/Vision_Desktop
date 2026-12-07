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
using Xunit;

namespace Vision.Tests;

// Service d'analyse IA avec faux client et faux FFmpeg :
// refus (permission, consentement, confidentialite, cle), succes,
// nettoyage du dossier temporaire meme en echec, cascade clip -> analyses.
public sealed class VideoAnalysisServiceTests
{
    private const string ValidAiJson = """
        { "summary": "Résumé IA de test", "dribbling": { "observations": ["ok"], "score": 80, "confidence": 0.9 } }
        """;

    [Fact]
    public async Task Analyze_RefusedWithoutPermission()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var act = async () => await fixture.Service(UserRole.Doctor, fixture.DoctorUserId).AnalyzeAsync(clipId);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Analyze_RefusedWithoutConsent()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: false, consentNote: null);

        var act = async () => await fixture.Service().AnalyzeAsync(clipId);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("consentement");
    }

    [Fact]
    public async Task Analyze_RefusedWithoutPrivacyAcceptance()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.AdminUserId, AiSettingKeys.PrivacyAccepted, null);
        fixture.Secrets.SetKey("sk-test");
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var act = async () => await fixture.Service().AnalyzeAsync(clipId);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("confidentialité");
    }

    [Fact]
    public async Task Analyze_RefusedWithoutKeyNorDemo()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.PrimaryConfigured = false;
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var act = async () => await fixture.Service().AnalyzeAsync(clipId);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("non configuré");
    }

    [Fact]
    public async Task Analyze_MinorWithoutConsentNote_Refused()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Secrets.SetKey("sk-test");
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null, minor: true);

        var act = async () => await fixture.Service().AnalyzeAsync(clipId);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("mineur");
    }

    [Fact]
    public async Task Analyze_Success_RecordsDoneAndCleansTempFolder()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Secrets.SetKey("sk-test");
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var info = await fixture.Service().AnalyzeAsync(clipId);

        info.Status.Should().Be(VideoAnalysisStatus.Done);
        info.Model.Should().StartWith("anthropic:");
        info.IsDemo.Should().BeFalse();
        info.FramesCount.Should().BeGreaterThan(0);
        info.Summary.Should().Be("Résumé IA de test");
        info.Result!.Dribbling.Score.Should().Be(80);
        fixture.LeftOverTempDirs().Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_DemoMode_WithoutKey()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Settings.Set(fixture.AdminUserId, AiSettingKeys.DemoMode, "true");
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var info = await fixture.Service().AnalyzeAsync(clipId);

        info.Status.Should().Be(VideoAnalysisStatus.Done);
        info.IsDemo.Should().BeTrue();
        info.Summary.Should().Contain("DÉMONSTRATION");
        fixture.LeftOverTempDirs().Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_Failure_RecordsFailedAndStillCleansTempFolder()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Secrets.SetKey("sk-test");
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var info = await fixture.Service(ai: new FailingAiClient()).AnalyzeAsync(clipId);

        info.Status.Should().Be(VideoAnalysisStatus.Failed);
        info.ErrorMessage.Should().Contain("boom");
        fixture.LeftOverTempDirs().Should().BeEmpty();
        (await fixture.AnalysisCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Analyze_FallbackUsedOnce_WhenPrimaryFailsRetryable()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Secrets.SetKey("sk-test");
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var info = await fixture.Service(ai: new FailingAiClient(), fallback: new FakeAiClient())
            .AnalyzeAsync(clipId);

        info.Status.Should().Be(VideoAnalysisStatus.Done);
        info.Model.Should().StartWith("gemini:");
        fixture.LeftOverTempDirs().Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_NoFallback_WhenFactoryProvidesNone()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Secrets.SetKey("sk-test");
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);

        var info = await fixture.Service(ai: new FailingAiClient()).AnalyzeAsync(clipId);

        info.Status.Should().Be(VideoAnalysisStatus.Failed);
        info.Model.Should().StartWith("anthropic:");
    }

    [Fact]
    public async Task DeletingClip_CascadesAnalyses()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clipId = await fixture.SeedClipAsync(consent: true, consentNote: null);
        await fixture.SeedAnalysisAsync(clipId);

        await fixture.DeleteClipRowAsync(clipId);

        (await fixture.AnalysisCountAsync()).Should().Be(0);
    }

    // ===== Fixture =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<VisionDbContext> _factory;
        public string TempRoot { get; } = Path.Combine(Path.GetTempPath(), $"vision-ai-{Guid.NewGuid():N}");
        public FakeAppSettings Settings { get; } = new();
        public FakeSecrets Secrets { get; } = new();
        public Guid AdminUserId { get; } = Guid.NewGuid();
        public Guid DoctorUserId { get; } = Guid.NewGuid();
        public Guid PlayerId { get; } = Guid.NewGuid();
        public Guid MinorPlayerId { get; } = Guid.NewGuid();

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
            Directory.CreateDirectory(fixture.TempRoot);

            await using (var db = await factory.CreateDbContextAsync())
            {
                await db.Database.EnsureCreatedAsync();
                db.Users.AddRange(
                    new User { Id = fixture.AdminUserId, Username = "admin", DisplayName = "Admin", Role = UserRole.Admin, IsActive = true },
                    new User { Id = fixture.DoctorUserId, Username = "doc", DisplayName = "Doc", Role = UserRole.Doctor, IsActive = true });
                db.Players.AddRange(
                    new Player { Id = fixture.PlayerId, FirstName = "Ailier", LastName = "Adulte", PrimaryPosition = Position.Winger, DateOfBirth = DateTime.Today.AddYears(-24) },
                    new Player { Id = fixture.MinorPlayerId, FirstName = "Ailier", LastName = "Mineur", PrimaryPosition = Position.Winger, DateOfBirth = DateTime.Today.AddYears(-15) });
                await db.SaveChangesAsync();
            }

            // Confidentialite acceptee par defaut pour l'admin (sauf test dedie)
            fixture.Settings.Set(fixture.AdminUserId, AiSettingKeys.PrivacyAccepted, "true");
            return fixture;
        }

        public bool PrimaryConfigured { get; set; } = true;

        public VideoAnalysisService Service(UserRole role = UserRole.Admin, Guid? userId = null, IAiClient? ai = null,
            IAiClient? fallback = null)
        {
            var id = userId ?? AdminUserId;
            var user = new User { Id = id, Username = "test", DisplayName = "Test", Role = role, IsActive = true };
            var factory = new FakeAiFactory(Settings, id, ai ?? new FakeAiClient(), PrimaryConfigured, fallback);
            return new VideoAnalysisService(_factory, new FakeCurrentUser(user),
                new FakeFfmpegService(), factory, new DemoAiClient(),
                Settings, Secrets, new FakeAudit(), TempRoot);
        }

        public async Task<Guid> SeedClipAsync(bool consent, string? consentNote, bool minor = false)
        {
            var clipId = Guid.NewGuid();
            await using var db = await _factory.CreateDbContextAsync();
            db.VideoClips.Add(new VideoClip
            {
                Id = clipId,
                PlayerId = minor ? MinorPlayerId : PlayerId,
                Title = "Clip test",
                FilePath = Path.Combine(TempRoot, "clip.mp4"),
                DurationSec = 120,
                RecordedAt = DateTime.Today,
                UploadedById = AdminUserId,
                ConsentConfirmed = consent,
                ConsentNote = consentNote
            });
            await db.SaveChangesAsync();
            return clipId;
        }

        public async Task SeedAnalysisAsync(Guid clipId)
        {
            await using var db = await _factory.CreateDbContextAsync();
            db.VideoAnalyses.Add(new VideoAnalysis
            {
                ClipId = clipId, Model = "test", Status = VideoAnalysisStatus.Done,
                Summary = "s", RawJson = "{}", CreatedById = AdminUserId
            });
            await db.SaveChangesAsync();
        }

        public async Task DeleteClipRowAsync(Guid clipId)
        {
            await using var db = await _factory.CreateDbContextAsync();
            var clip = await db.VideoClips.FirstAsync(c => c.Id == clipId);
            db.VideoClips.Remove(clip);
            await db.SaveChangesAsync();
        }

        public async Task<int> AnalysisCountAsync()
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.VideoAnalyses.CountAsync();
        }

        public string[] LeftOverTempDirs() =>
            Directory.Exists(TempRoot)
                ? Directory.GetDirectories(TempRoot, "vision-ai-frames-*")
                : [];

        public async ValueTask DisposeAsync()
        {
            await _connection.DisposeAsync();
            try { Directory.Delete(TempRoot, recursive: true); } catch { /* nettoyage au mieux */ }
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

    private sealed class FakeAiClient : IAiClient
    {
        public Task<string> SendAsync(AiRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(ValidAiJson);
        public Task<string> TestAsync(string model, CancellationToken cancellationToken = default) =>
            Task.FromResult("OK");
    }

    private sealed class FailingAiClient : IAiClient
    {
        public Task<string> SendAsync(AiRequest request, CancellationToken cancellationToken = default) =>
            throw new AiApiException("boom reseau", retryable: true);
        public Task<string> TestAsync(string model, CancellationToken cancellationToken = default) =>
            Task.FromResult("OK");
    }

    // Factory factice : selection explicite, confidentialite lue dans les reglages du test
    private sealed class FakeAiFactory : IAiClientFactory
    {
        private readonly FakeAppSettings _settings;
        private readonly Guid _userId;
        private readonly IAiClient _primary;
        private readonly bool _configured;
        private readonly IAiClient? _fallback;

        public FakeAiFactory(FakeAppSettings settings, Guid userId, IAiClient primary, bool configured = true,
            IAiClient? fallback = null)
        {
            _settings = settings;
            _userId = userId;
            _primary = primary;
            _configured = configured;
            _fallback = fallback;
        }

        public IAiClient GetClient(AiProvider provider) =>
            provider == AiProvider.Gemini && _fallback != null ? _fallback : _primary;

        public string SecretKeyFor(AiProvider provider) => provider == AiProvider.Gemini
            ? SecretKeys.GeminiApiKey
            : SecretKeys.AnthropicApiKey;

        public Task<bool> IsConfiguredAsync(AiProvider provider, CancellationToken cancellationToken = default) =>
            Task.FromResult(provider == AiProvider.Gemini ? _fallback != null : _configured);

        public async Task<bool> PrivacyAcceptedAsync(AiProvider provider, CancellationToken cancellationToken = default)
        {
            if (await _settings.GetAsync(_userId, AiSettingKeys.PrivacyKey(provider), cancellationToken) == "true")
                return true;
            return provider == AiProvider.Anthropic &&
                   await _settings.GetAsync(_userId, AiSettingKeys.PrivacyAccepted, cancellationToken) == "true";
        }

        public Task<AiProviderSelection?> ResolveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_configured
                ? new AiProviderSelection(AiProvider.Anthropic, _primary,
                    _fallback != null ? AiProvider.Gemini : null, _fallback)
                : null);

        public Task<string> GetModelAsync(AiProvider provider, CancellationToken cancellationToken = default) =>
            Task.FromResult(AiSettingKeys.DefaultModelFor(provider));
    }

    private sealed class FakeFfmpegService : IFfmpegService
    {
        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<string?> GetExecutablePathAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>("ffmpeg-factice");
        public Task<double?> GetDurationAsync(string filePath, CancellationToken cancellationToken = default) =>
            Task.FromResult<double?>(120);
        public async Task CreateThumbnailAsync(string inputPath, string outputPath, double atSeconds,
            CancellationToken cancellationToken = default) =>
            await File.WriteAllBytesAsync(outputPath, [0xFF, 0xD8], cancellationToken);
        public async Task ExtractFrameAsync(string inputPath, string outputPath, double atSeconds,
            CancellationToken cancellationToken = default) =>
            await File.WriteAllBytesAsync(outputPath, [0xFF, 0xD8, 0xFF], cancellationToken);
        public async Task CutAsync(string inputPath, string outputPath, double startSec, double endSec,
            IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
            await File.WriteAllBytesAsync(outputPath, [1], cancellationToken);
        public async Task ConvertToMp4Async(string inputPath, string outputPath,
            IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
            await File.WriteAllBytesAsync(outputPath, [1], cancellationToken);
    }

    private sealed class FakeAppSettings : IAppSettingService
    {
        private readonly Dictionary<(Guid, string), string?> _values = [];
        public void Set(Guid userId, string key, string? value) => _values[(userId, key)] = value;
        public Task<string?> GetAsync(Guid userId, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_values.TryGetValue((userId, key), out var value) ? value : null);
        public Task SetAsync(Guid userId, string key, string value, CancellationToken cancellationToken = default)
        {
            _values[(userId, key)] = value;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSecrets : ISecretStore
    {
        private string? _key;
        public void SetKey(string? key) => _key = key;
        public Task<string?> GetAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_key);
        public Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
        {
            _key = value;
            return Task.CompletedTask;
        }
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            _key = null;
            return Task.CompletedTask;
        }
        public Task<bool> ContainsAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(!string.IsNullOrEmpty(_key));
    }

    private sealed class FakeAudit : IAuditLogService
    {
        public Task LogAsync(Guid userId, string action, string entityType, string? entityId = null) =>
            Task.CompletedTask;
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
