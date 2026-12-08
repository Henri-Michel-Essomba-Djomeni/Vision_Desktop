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

// Export PDF d'une composition (complete, incomplete, sans remplacants)
// et visibilite portail des strategies liees a une composition publiee
public sealed class TacticsExportTests
{
    private static readonly DateTime Today = DateTime.Today;

    [Fact]
    public async Task ExportPdf_CompleteIncompleteAndNoBench_DoNotThrow()
    {
        await using var fixture = await Fixture.CreateAsync();
        var head = fixture.Lineups(fixture.Admin);
        var export = fixture.Export(fixture.Admin);

        // Composition complete
        var complete = await head.CreateAsync(new LineupCreateRequest(
            "Complete", FormationCode.Four442, "Adversaire", Today.AddDays(2), null));
        await head.UpdateSlotsAsync(complete.Id,
        [
            new(0, fixture.Players[0].Id, true, "Rester sur sa ligne"),
            new(1, fixture.Players[1].Id, false, null),
            new(2, fixture.Players[2].Id, false, null),
            new(3, fixture.Players[3].Id, false, null),
            new(4, fixture.Players[4].Id, false, null),
            new(5, fixture.Players[5].Id, false, null),
            new(6, fixture.Players[6].Id, false, null),
            new(7, fixture.Players[7].Id, false, null),
            new(8, fixture.Players[8].Id, false, null),
            new(9, fixture.Players[9].Id, false, "Presser haut"),
            new(10, fixture.Players[10].Id, false, null)
        ]);

        var completePdf = fixture.TempPdf("complete");
        await export.ExportPdfAsync(complete.Id, completePdf);
        new FileInfo(completePdf).Length.Should().BeGreaterThan(1000);

        // Composition incomplete (aucun joueur place)
        var empty = await head.CreateAsync(new LineupCreateRequest(
            "Vide", FormationCode.Four333, null, null, null));
        var emptyPdf = fixture.TempPdf("vide");
        await export.ExportPdfAsync(empty.Id, emptyPdf);
        new FileInfo(emptyPdf).Length.Should().BeGreaterThan(1000);

        // Sans remplacants (postes du banc supprimes en base)
        await using (var db = fixture.NewDb())
        {
            var bench = await db.LineupSlots.Where(s => s.LineupId == empty.Id && !s.IsStarter).ToListAsync();
            db.LineupSlots.RemoveRange(bench);
            await db.SaveChangesAsync();
        }
        var noBenchPdf = fixture.TempPdf("nobench");
        await export.ExportPdfAsync(empty.Id, noBenchPdf);
        new FileInfo(noBenchPdf).Length.Should().BeGreaterThan(1000);
    }

    [Fact]
    public async Task PortalStrategies_SquadLinkedVisibleToConcernedPlayerOnly()
    {
        await using var fixture = await Fixture.CreateAsync();
        var head = fixture.Lineups(fixture.Admin);
        var tactics = fixture.Tactics(fixture.Admin);

        var lineup = await head.CreateAsync(new LineupCreateRequest(
            "Onze portail", FormationCode.Four442, null, null, null));
        await head.UpdateSlotsAsync(lineup.Id,
        [
            new(0, fixture.Players[0].Id, true, null),
            new(1, fixture.Players[1].Id, false, null),
            new(2, fixture.Players[2].Id, false, null),
            new(3, fixture.Players[3].Id, false, null),
            new(4, fixture.Players[4].Id, false, null),
            new(5, fixture.Players[5].Id, false, null),
            new(6, fixture.Players[6].Id, false, null),
            new(7, fixture.Players[7].Id, false, null),
            new(8, fixture.Players[8].Id, false, null),
            new(9, fixture.Players[9].Id, false, null),
            new(10, fixture.Players[10].Id, false, null)
        ]);
        await head.PublishAsync(lineup.Id);

        await tactics.CreateStrategyAsync(new StrategyCreateRequest(
            "Pressing haut", "Déclencher à la passe vers l'arrière.",
            null, lineup.Id, StrategyVisibility.Squad, Publish: true));
        await tactics.CreateStrategyAsync(new StrategyCreateRequest(
            "Note staff", "Réservée au staff.", null, lineup.Id, StrategyVisibility.Staff, Publish: true));

        var gkStrategies = await fixture.Tactics(fixture.GkUser).GetStrategiesAsync();
        gkStrategies.Should().ContainSingle().Which.Title.Should().Be("Pressing haut");

        var extraStrategies = await fixture.Tactics(fixture.ExtraUser).GetStrategiesAsync();
        extraStrategies.Should().BeEmpty("le joueur supplementaire n'est pas dans la composition liee");
    }

    // ===== Fixture =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _path;
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory Factory { get; }
        public User Admin { get; private set; } = null!;
        public User GkUser { get; private set; } = null!;
        public User ExtraUser { get; private set; } = null!;
        public List<Player> Players { get; } = [];

        private Fixture(string path, DbContextOptions<VisionDbContext> options)
        {
            _path = path;
            _options = options;
            Factory = new TestDbFactory(options);
        }

        public static async Task<Fixture> CreateAsync()
        {
            var path = Path.Combine(Path.GetTempPath(), $"vision-tactics-export-{Guid.NewGuid():N}.db");
            var options = new DbContextOptionsBuilder<VisionDbContext>()
                .UseSqlite($"Data Source={path}").Options;
            var fixture = new Fixture(path, options);
            await using var db = fixture.NewDb();
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");

            var admin = new User { Username = "admin", DisplayName = "Admin", Role = UserRole.Admin, PasswordHash = "x", IsActive = true };
            var positions = new[]
            {
                Position.Goalkeeper, Position.FullBack, Position.CentreBack, Position.CentreBack,
                Position.FullBack, Position.Winger, Position.CentralMid, Position.CentralMid,
                Position.Winger, Position.Striker, Position.Striker, Position.CentralMid
            };
            for (var i = 0; i < positions.Length; i++)
            {
                fixture.Players.Add(new Player
                {
                    FirstName = $"P{i}", LastName = "Test",
                    DateOfBirth = Today.AddYears(-22).AddDays(-i * 7),
                    Nationality = "Camerounaise", HeightCm = 180, WeightKg = 75,
                    PreferredFoot = Foot.Right, PrimaryPosition = positions[i],
                    Status = PlayerStatus.Tracked, CreatedAt = DateTime.UtcNow
                });
            }
            var extra = new Player
            {
                FirstName = "Extra", LastName = "Test",
                DateOfBirth = Today.AddYears(-24), Nationality = "Camerounaise",
                HeightCm = 178, WeightKg = 72, PreferredFoot = Foot.Left,
                PrimaryPosition = Position.CentralMid, Status = PlayerStatus.Tracked,
                CreatedAt = DateTime.UtcNow
            };
            fixture.GkUser = new User
            {
                Username = "joueur.gk", DisplayName = "P0 Test", Role = UserRole.Player,
                PasswordHash = "x", IsActive = true, PlayerId = fixture.Players[0].Id
            };
            fixture.ExtraUser = new User
            {
                Username = "joueur.extra", DisplayName = "Extra Test", Role = UserRole.Player,
                PasswordHash = "x", IsActive = true, PlayerId = extra.Id
            };
            db.Users.AddRange(admin, fixture.GkUser, fixture.ExtraUser);
            db.Players.AddRange(fixture.Players);
            db.Players.Add(extra);
            await db.SaveChangesAsync();

            fixture.Admin = admin;
            return fixture;
        }

        public VisionDbContext NewDb() => new(_options);

        public string TempPdf(string name) =>
            Path.Combine(Path.GetTempPath(), $"vision-lineup-{name}-{Guid.NewGuid():N}.pdf");

        public LineupService Lineups(User user) => new(Factory, new FakeCurrentUser(user),
            new ScoringServiceAdapter(), new FakeSettingsService());

        public TacticsService Tactics(User user) => new(Factory, new FakeCurrentUser(user));

        public TacticsExportService Export(User user) => new(Factory, new FakeCurrentUser(user));

        public async ValueTask DisposeAsync()
        {
            SqliteConnection.ClearAllPools();
            await Task.Delay(10);
            try { File.Delete(_path); } catch { /* nettoyage au mieux */ }
        }
    }

    private sealed class TestDbFactory(DbContextOptions<VisionDbContext> options)
        : IDbContextFactory<VisionDbContext>
    {
        public VisionDbContext CreateDbContext() => new(options);
        public Task<VisionDbContext> CreateDbContextAsync(CancellationToken ct = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class ScoringServiceAdapter : IScoringEngine
    {
        private readonly ScoringEngine _engine = new();
        public ScoreResult Compute(PlayerScoringInput input, ScoringConfig config) =>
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
