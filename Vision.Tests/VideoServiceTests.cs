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

// Service video avec faux FFmpeg : consentement, mineurs, extensions,
// permissions par poste, anti-traversal et suppression en cascade.
public sealed class VideoServiceTests
{
    [Fact]
    public async Task Import_RefusedWithoutConsent()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = fixture.WriteSource("clip.mp4");

        var act = async () => await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.AdultWingerId, source, "Match", DateTime.Today, ConsentConfirmed: false, ConsentNote: null));

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("Consentement");
        (await fixture.ClipCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Import_MinorRequiresConsentNote()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = fixture.WriteSource("clip.mp4");

        var act = async () => await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.MinorWingerId, source, "Match", DateTime.Today, ConsentConfirmed: true, ConsentNote: null));

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("mineur");

        var id = await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.MinorWingerId, source, "Match", DateTime.Today, ConsentConfirmed: true,
            ConsentNote: "Tuteur légal (mère)"));
        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Import_RefusesUnknownExtension()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = fixture.WriteSource("notes.txt");

        var act = async () => await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.AdultWingerId, source, "Doc", DateTime.Today, ConsentConfirmed: true, ConsentNote: null));

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("Extension");
    }

    [Fact]
    public async Task Import_SuccessCopiesUnderMediaRootWithThumbnailAndDuration()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = fixture.WriteSource("match 1.mp4");

        var id = await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.AdultWingerId, source, "Match aller", DateTime.Today, ConsentConfirmed: true, ConsentNote: null));

        var clip = await fixture.GetClipAsync(id);
        clip.Should().NotBeNull();
        clip!.FilePath.Should().Be(Path.Combine(fixture.MediaRoot, "videos",
            fixture.AdultWingerId.ToString(), id + ".mp4"));
        File.Exists(clip.FilePath).Should().BeTrue();
        clip.DurationSec.Should().BeApproximately(120, 0.001);
        clip.ThumbnailPath.Should().NotBeNull();
        File.Exists(clip.ThumbnailPath!).Should().BeTrue();
        clip.ConsentConfirmed.Should().BeTrue();
    }

    [Fact]
    public async Task Permissions_GoalkeeperCoachCannotSeeStrikerVideos_PlayerRefused()
    {
        await using var fixture = await Fixture.CreateAsync();

        var gkAct = async () => await fixture.Service(UserRole.GoalkeeperCoach, fixture.GoalkeeperCoachUserId)
            .ListForPlayerAsync(fixture.AdultStrikerId);
        await gkAct.Should().ThrowAsync<UnauthorizedAccessException>();

        var own = await fixture.Service(UserRole.GoalkeeperCoach, fixture.GoalkeeperCoachUserId)
            .ListForPlayerAsync(fixture.GoalkeeperId);
        own.Should().BeEmpty();

        // Le joueur ne voit que ses propres clips marques visibles (16b)
        var source = fixture.WriteSource("perso.mp4");
        var clipId = await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.AdultWingerId, source, "Clip perso", DateTime.Today, ConsentConfirmed: true, ConsentNote: null));
        var playerService = fixture.Service(UserRole.Player, fixture.PlayerUserId, fixture.AdultWingerId);
        (await playerService.ListForPlayerAsync(fixture.AdultWingerId)).Should().BeEmpty(
            "le clip n'est pas encore marque visible pour le joueur");

        await fixture.Service().SetVisibleToPlayerAsync(clipId, true);
        var visible = await playerService.ListForPlayerAsync(fixture.AdultWingerId);
        visible.Should().ContainSingle().Which.Id.Should().Be(clipId);

        var otherAct = async () => await playerService.ListForPlayerAsync(fixture.GoalkeeperId);
        await otherAct.Should().ThrowAsync<UnauthorizedAccessException>();

        var doctorAct = async () => await fixture.Service(UserRole.Doctor, fixture.DoctorUserId).ListAllAsync();
        await doctorAct.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Delete_RemovesMarkersAndFiles_ButNotFilesOutsideMediaRoot()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = fixture.WriteSource("clip.mp4");
        var id = await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.AdultWingerId, source, "Match", DateTime.Today, ConsentConfirmed: true, ConsentNote: null));
        await fixture.Service().AddMarkerAsync(id, 10, VideoMarkerType.Goal);
        await fixture.Service().AddMarkerAsync(id, 20, VideoMarkerType.Mistake);
        var clip = await fixture.GetClipAsync(id);

        // Fichier plante hors de la racine media : il ne doit jamais etre supprime
        var evilPath = Path.Combine(fixture.TempDir, "evil.mp4");
        await File.WriteAllBytesAsync(evilPath, [9]);
        await fixture.SetClipFilePathAsync(id, evilPath);

        await fixture.Service().DeleteAsync(id);

        (await fixture.ClipCountAsync()).Should().Be(0);
        (await fixture.MarkerCountAsync()).Should().Be(0);
        File.Exists(evilPath).Should().BeTrue("le fichier hors racine ne doit pas etre touche");
        File.Exists(clip!.ThumbnailPath!).Should().BeFalse("la miniature, elle, est sous la racine et supprimee");
    }

    [Fact]
    public async Task Cut_CreatesChildClip()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = fixture.WriteSource("clip.mp4");
        var id = await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.AdultWingerId, source, "Match", DateTime.Today, ConsentConfirmed: true, ConsentNote: null));

        var cutId = await fixture.Service().CutAsync(id, 10, 25);

        var cut = await fixture.GetClipAsync(cutId);
        cut.Should().NotBeNull();
        cut!.ParentClipId.Should().Be(id);
        cut.Source.Should().Be(VideoSource.Cut);
        cut.DurationSec.Should().BeApproximately(15, 0.001);
        File.Exists(cut.FilePath).Should().BeTrue();
    }

    [Fact]
    public async Task Markers_ValidationAndCrud()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = fixture.WriteSource("clip.mp4");
        var id = await fixture.Service().ImportAsync(new ImportVideoRequest(
            fixture.AdultWingerId, source, "Match", DateTime.Today, ConsentConfirmed: true, ConsentNote: null));

        var negative = async () => await fixture.Service().AddMarkerAsync(id, -1, VideoMarkerType.Pass);
        await negative.Should().ThrowAsync<InvalidOperationException>();

        var beyond = async () => await fixture.Service().AddMarkerAsync(id, 999, VideoMarkerType.Pass);
        await beyond.Should().ThrowAsync<InvalidOperationException>();

        var markerId = await fixture.Service().AddMarkerAsync(id, 12.5, VideoMarkerType.Dribble, " beau dribble ");
        await fixture.Service().UpdateMarkerAsync(markerId, VideoMarkerType.Goal, "but !");
        var markers = await fixture.Service().GetMarkersAsync(id);
        markers.Should().ContainSingle().Which.Type.Should().Be(VideoMarkerType.Goal);

        await fixture.Service().DeleteMarkerAsync(markerId);
        (await fixture.MarkerCountAsync()).Should().Be(0);
    }

    [Fact]
    public void MediaPathGuard_BlocksTraversal()
    {
        var root = Path.Combine(Path.GetTempPath(), "vision-media");
        MediaPathGuard.IsInsideRoot(Path.Combine(root, "videos", "a.mp4"), root).Should().BeTrue();
        MediaPathGuard.IsInsideRoot(Path.Combine(root, "..", "evil.mp4"), root).Should().BeFalse();
        MediaPathGuard.IsInsideRoot(@"C:\ailleurs\evil.mp4", root).Should().BeFalse();

        var act = () => MediaPathGuard.EnsureInsideRoot(Path.Combine(root, "..", "evil.mp4"), root);
        act.Should().Throw<InvalidOperationException>();
    }

    // ===== Fixture (SQLite en memoire + faux FFmpeg + dossier media temporaire) =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<VisionDbContext> _factory;
        public string TempDir { get; } = Path.Combine(Path.GetTempPath(), $"vision-video-{Guid.NewGuid():N}");
        public string MediaRoot => Path.Combine(TempDir, "media");
        public FakeAudit Audit { get; } = new();

        public Guid AdultWingerId { get; } = Guid.NewGuid();
        public Guid MinorWingerId { get; } = Guid.NewGuid();
        public Guid AdultStrikerId { get; } = Guid.NewGuid();
        public Guid GoalkeeperId { get; } = Guid.NewGuid();
        public Guid AdminUserId { get; } = Guid.NewGuid();
        public Guid GoalkeeperCoachUserId { get; } = Guid.NewGuid();
        public Guid PlayerUserId { get; } = Guid.NewGuid();
        public Guid DoctorUserId { get; } = Guid.NewGuid();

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
            Directory.CreateDirectory(fixture.TempDir);

            var today = DateTime.Today;
            await using (var db = await factory.CreateDbContextAsync())
            {
                await db.Database.EnsureCreatedAsync();
                db.Users.AddRange(
                    fixture.User(fixture.AdminUserId, "admin", UserRole.Admin, null),
                    fixture.User(fixture.GoalkeeperCoachUserId, "coach-gk", UserRole.GoalkeeperCoach, null),
                    fixture.User(fixture.PlayerUserId, "joueur", UserRole.Player, fixture.AdultWingerId),
                    fixture.User(fixture.DoctorUserId, "medecin", UserRole.Doctor, null));
                db.Players.AddRange(
                    fixture.Player(fixture.AdultWingerId, "Ailier", "Adulte", Position.Winger, today.AddYears(-24)),
                    fixture.Player(fixture.MinorWingerId, "Ailier", "Mineur", Position.Winger, today.AddYears(-15)),
                    fixture.Player(fixture.AdultStrikerId, "Attaquant", "Adulte", Position.Striker, today.AddYears(-25)),
                    fixture.Player(fixture.GoalkeeperId, "Gardien", "Adulte", Position.Goalkeeper, today.AddYears(-27)));
                await db.SaveChangesAsync();
            }
            return fixture;
        }

        private User User(Guid id, string username, UserRole role, Guid? playerId) => new()
        {
            Id = id, Username = username, DisplayName = username, Role = role,
            PlayerId = playerId, IsActive = true
        };

        private Player Player(Guid id, string first, string last, Position position, DateTime dob) => new()
        {
            Id = id, FirstName = first, LastName = last, PrimaryPosition = position, DateOfBirth = dob
        };

        public VideoService Service() => Service(UserRole.Admin, AdminUserId);

        public VideoService Service(UserRole role, Guid userId, Guid? playerId = null)
        {
            var user = new User
            {
                Id = userId, Username = role.ToString(), DisplayName = "Test",
                Role = role, PlayerId = playerId, IsActive = true
            };
            return new VideoService(_factory, new FakeCurrentUser(user),
                new FakeFfmpegService(), Audit, new FakeAppSettings(), MediaRoot);
        }

        public string WriteSource(string name)
        {
            var path = Path.Combine(TempDir, name);
            File.WriteAllBytes(path, [1, 2, 3, 4]);
            return path;
        }

        public async Task<VideoClip?> GetClipAsync(Guid id)
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.VideoClips.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<int> ClipCountAsync()
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.VideoClips.CountAsync();
        }

        public async Task<int> MarkerCountAsync()
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.VideoMarkers.CountAsync();
        }

        public async Task SetClipFilePathAsync(Guid clipId, string path)
        {
            await using var db = await _factory.CreateDbContextAsync();
            var clip = await db.VideoClips.FirstAsync(c => c.Id == clipId);
            clip.FilePath = path;
            await db.SaveChangesAsync();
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
            IProgress<double>? progress = null, CancellationToken cancellationToken = default)
        {
            await File.WriteAllBytesAsync(outputPath, [1, 2], cancellationToken);
            progress?.Report(100);
        }
        public async Task ConvertToMp4Async(string inputPath, string outputPath,
            IProgress<double>? progress = null, CancellationToken cancellationToken = default)
        {
            await File.WriteAllBytesAsync(outputPath, [1, 2], cancellationToken);
            progress?.Report(100);
        }
    }

    private sealed class FakeAppSettings : IAppSettingService
    {
        public Task<string?> GetAsync(Guid userId, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(null);
        public Task SetAsync(Guid userId, string key, string value, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeAudit : IAuditLogService
    {
        public List<string> Actions { get; } = [];
        public Task LogAsync(Guid userId, string action, string entityType, string? entityId = null)
        {
            Actions.Add(action);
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
