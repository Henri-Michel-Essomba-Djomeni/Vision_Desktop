using System.Diagnostics;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Non parallelisee : le test de demarrage complet est sensible a la charge de la machine
[CollectionDefinition("BenchmarkSeed", DisableParallelization = true)]
public sealed class BenchmarkSeedCollection
{
}

// Seed elargi deterministe et idempotent, historique hebdomadaire idempotent,
// un instantane par jour, permissions du benchmark et demarrage complet rapide
[Collection("BenchmarkSeed")]
public sealed class BenchmarkSeedAndSnapshotTests
{
    [Fact]
    public async Task LargeSquad_IsIdempotent_Deterministic_AndBalanced()
    {
        await using var first = await SeededFixture.CreateAsync();
        var count1 = await first.CountPlayersAsync();
        var byPosition = await first.CountByPositionAsync();
        var young = await first.CountYoungAsync();

        count1.Should().BeGreaterThanOrEqualTo(140);
        byPosition.Should().HaveCount(8);
        byPosition.Values.Should().AllSatisfy(c => c.Should().BeGreaterThanOrEqualTo(12));
        young.Should().BeGreaterThanOrEqualTo(40);

        await SeedData.EnsureLargeSquadAsync(first.NewDb());
        (await first.CountPlayersAsync()).Should().Be(count1, "le second appel ne doit rien ajouter");

        await using var second = await SeededFixture.CreateAsync();
        var names1 = await first.NamesAsync();
        var names2 = await second.NamesAsync();
        names2.Should().Equal(names1, "le seed elargi doit etre deterministe");
    }

    [Fact]
    public async Task SnapshotHistory_IsIdempotent_Weekly()
    {
        await using var fixture = await SeededFixture.CreateAsync();
        var engine = new ScoringServiceAdapter();
        var config = DefaultScoringConfig.Create();

        await SeedData.EnsureSnapshotHistoryAsync(fixture.NewDb(), engine, config);
        var count1 = await fixture.CountSnapshotsAsync();
        count1.Should().BeGreaterThan(1000);

        await SeedData.EnsureSnapshotHistoryAsync(fixture.NewDb(), engine, config);
        (await fixture.CountSnapshotsAsync()).Should().Be(count1);
    }

    [Fact]
    public async Task Capture_IsOnePerDay_AndOverwrites()
    {
        await using var fixture = await SeededFixture.CreateAsync();
        var admin = await fixture.FirstUserAsync("admin");
        var playerId = await fixture.FirstPlayerIdAsync();
        var service = new SnapshotService(fixture.Factory, new FakeCurrentUser(admin),
            new ScoringServiceAdapter(), new FakeSettingsService());

        await service.CaptureAsync(playerId);
        await service.CaptureAsync(playerId);

        var today = await fixture.CountSnapshotsAsync(playerId, DateTime.Today);
        today.Should().Be(1);
    }

    [Fact]
    public async Task BenchmarkPermissions_PlayerOwnOnly_StaffScoped()
    {
        await using var fixture = await SeededFixture.CreateAsync();
        var gkCoach = await fixture.FirstUserAsync("coach.gardiens");
        var gkPlayerId = await fixture.FirstPlayerIdAsync(Position.Goalkeeper);
        var strikerId = await fixture.FirstPlayerIdAsync(Position.Striker);

        var coachService = fixture.BenchmarkService(gkCoach);
        var staff = await coachService.GetStaffAsync(gkPlayerId);
        staff.Cohort.Should().NotBeEmpty();
        staff.Cohort.Should().AllSatisfy(m => m.FullName.Should().NotBeEmpty());

        var scopeAct = async () => await coachService.GetStaffAsync(strikerId);
        await scopeAct.Should().ThrowAsync<UnauthorizedAccessException>();

        var playerUser = new User
        {
            Id = Guid.NewGuid(), Username = "joueur-test", DisplayName = "Joueur Test",
            Role = UserRole.Player, PlayerId = gkPlayerId, IsActive = true
        };
        var playerService = fixture.BenchmarkService(playerUser);
        var own = await playerService.GetAsync(gkPlayerId);
        own.IsSufficient.Should().BeTrue();

        var otherAct = async () => await playerService.GetAsync(strikerId);
        await otherAct.Should().ThrowAsync<UnauthorizedAccessException>();

        var staffAsPlayer = async () => await playerService.GetStaffAsync(gkPlayerId);
        await staffAsPlayer.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task FullStartup_Under45Seconds()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vision-startup-{Guid.NewGuid():N}.db");
        var connection = new SqliteConnection($"Data Source={path}");
        try
        {
            // MEME chemin qu'au demarrage de l'application : WAL + NORMAL avant les migrations
            await connection.OpenAsync();
            var pragma = connection.CreateCommand();
            pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;";
            await pragma.ExecuteNonQueryAsync();
            var options = new DbContextOptionsBuilder<VisionDbContext>()
                .UseSqlite(connection).Options;
            var sw = Stopwatch.StartNew();
            await using var db = new VisionDbContext(options);
            await db.Database.MigrateAsync();
            await SeedData.EnsureSeedAsync(db);
            await SeedData.EnsureRolesAsync(db);
            await SeedData.EnsureLargeSquadAsync(db);
            await SeedData.EnsureSnapshotHistoryAsync(db, new ScoringServiceAdapter(),
                DefaultScoringConfig.Create());
            sw.Stop();

            // Budget documente : 17,4 s mesures au calme le 07/12, puis 30-32 s le 08/12
            // machine saturee (Defender, taches de fond : CPU 65-100 %). Garde-fou
            // anti-regression a 45 s : le chargement cartesien d'origine ajoutait
            // a lui seul plus de 10 s au-dela de ces variations.
            sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(45));
            (await db.Players.CountAsync(p => p.Status != PlayerStatus.Archived))
                .Should().BeGreaterThanOrEqualTo(140);
        }
        finally
        {
            await connection.DisposeAsync();
            SqliteConnection.ClearAllPools();
            try { File.Delete(path); } catch { /* nettoyage au mieux */ }
        }
    }

    // ===== Fixture base fichier : un contexte neuf par appel, comme en production =====

    private sealed class SeededFixture : IAsyncDisposable
    {
        private readonly string _path;
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory Factory { get; }

        private SeededFixture(string path, DbContextOptions<VisionDbContext> options)
        {
            _path = path;
            _options = options;
            Factory = new TestDbFactory(options);
        }

        public static async Task<SeededFixture> CreateAsync()
        {
            var path = Path.Combine(Path.GetTempPath(), $"vision-bench-{Guid.NewGuid():N}.db");
            var options = new DbContextOptionsBuilder<VisionDbContext>()
                .UseSqlite($"Data Source={path}").Options;
            var fixture = new SeededFixture(path, options);
            await using var db = fixture.NewDb();
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
            await SeedData.EnsureSeedAsync(db);
            await SeedData.EnsureRolesAsync(db);
            await SeedData.EnsureLargeSquadAsync(db);
            return fixture;
        }

        public VisionDbContext NewDb() => new(_options);

        public async Task<int> CountPlayersAsync()
        {
            await using var db = NewDb();
            return await db.Players.CountAsync(p => p.Status != PlayerStatus.Archived);
        }

        public async Task<Dictionary<Position, int>> CountByPositionAsync()
        {
            await using var db = NewDb();
            return await db.Players.GroupBy(p => p.PrimaryPosition)
                .Select(g => new { Position = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Position, g => g.Count);
        }

        public async Task<int> CountYoungAsync()
        {
            await using var db = NewDb();
            var cutoff = DateTime.Today.AddYears(-22);
            return await db.Players.CountAsync(p => p.DateOfBirth > cutoff);
        }

        public async Task<List<string>> NamesAsync()
        {
            await using var db = NewDb();
            return await db.Players.AsNoTracking()
                .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
                .Select(p => p.FirstName + " " + p.LastName + "|" + p.PrimaryPosition + "|" + p.HeightCm)
                .ToListAsync();
        }

        public async Task<int> CountSnapshotsAsync() => await NewDb().PlayerSnapshots.CountAsync();

        public async Task<int> CountSnapshotsAsync(Guid playerId, DateTime date)
        {
            await using var db = NewDb();
            return await db.PlayerSnapshots.CountAsync(s => s.PlayerId == playerId && s.Date == date);
        }

        public async Task<User> FirstUserAsync(string username)
        {
            await using var db = NewDb();
            return await db.Users.AsNoTracking().FirstAsync(u => u.Username == username);
        }

        public async Task<Guid> FirstPlayerIdAsync(Position? position = null)
        {
            await using var db = NewDb();
            var query = db.Players.AsNoTracking().AsQueryable();
            if (position.HasValue) query = query.Where(p => p.PrimaryPosition == position.Value);
            var player = await query.FirstAsync();
            return player.Id;
        }

        public BenchmarkService BenchmarkService(User user) =>
            new(Factory, new FakeCurrentUser(user), new ScoringServiceAdapter(),
                new FakeSettingsService(), new Vision.Application.Benchmark.PeerBenchmarkService());

        public async ValueTask DisposeAsync()
        {
            SqliteConnection.ClearAllPools();
            await Task.Delay(10);
            try { File.Delete(_path); } catch { /* nettoyage au mieux */ }
        }
    }

    private sealed class TestDbFactory(DbContextOptions<VisionDbContext> options) : IDbContextFactory<VisionDbContext>
    {
        public VisionDbContext CreateDbContext() => new(options);
        public Task<VisionDbContext> CreateDbContextAsync(CancellationToken ct = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class ScoringServiceAdapter : IScoringEngine
    {
        private readonly ScoringEngine _engine = new();
        public Vision.Application.Models.ScoreResult Compute(
            Vision.Application.Models.PlayerScoringInput input, ScoringConfig config) =>
            _engine.Compute(input, config);
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public Task<ScoringConfig> GetConfigAsync() => Task.FromResult(DefaultScoringConfig.Create());
        public Task SaveConfigAsync(ScoringConfig config) => Task.CompletedTask;
        public Task ResetToDefaultAsync() => Task.CompletedTask;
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
