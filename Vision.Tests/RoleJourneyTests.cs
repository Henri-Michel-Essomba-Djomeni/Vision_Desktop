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

// Parcours de controle final : pour chacun des 13 roles, les services
// principaux reussissent ou levent UnauthorizedAccessException (jamais
// d'autre exception), selon la matrice et la portee du role.
public sealed class RoleJourneyTests
{
    private static readonly DateTime Today = DateTime.Today;

    [Fact]
    public async Task EveryRole_OnlySuccessOrUnauthorized_OnMainServices()
    {
        await using var fixture = await RoleJourneyFixture.CreateAsync();
        var failures = new List<string>();
        var table = new List<string>();

        foreach (var (role, user) in fixture.UsersByRole)
        {
            var players = fixture.Players(user);
            var calls = new List<(string Name, Func<Task> Call)>
            {
                ("profil joueur", async () => await players.GetProfileAsync(fixture.Gk.Id)),
                ("détection", async () => await fixture.Talent(user).SearchAsync(new TalentSearchCriteria())),
                ("comparateur", async () => await new ComparisonService(players)
                    .CompareAsync([fixture.Gk.Id, fixture.St.Id])),
                ("médical", async () => await fixture.Injuries(user).GetHistoryAsync(fixture.Gk.Id)),
                ("contrats", async () => await fixture.Career(user).GetContractsAsync(fixture.Gk.Id)),
                ("vidéos", async () => await fixture.Videos(user).ListForPlayerAsync(fixture.Gk.Id)),
                ("notifications", async () => await fixture.Notifications(user).GetForUserAsync()),
                ("tactique (liste)", async () => await fixture.Lineups(user).GetVisibleAsync()),
                ("proposition onze", async () => await fixture.Lineups(user)
                    .SuggestPlayersAsync(FormationCode.Four333)),
                ("sondages", async () => await fixture.Polls(user).GetForPlayerAsync(fixture.Gk.Id)),
                ("benchmark", async () => await fixture.Benchmark(user).GetAsync(fixture.Gk.Id)),
                ("activité", async () => await fixture.Activity(user)
                    .GetRangeAsync(fixture.Gk.Id, Today.AddDays(-7), Today)),
                ("matchs", async () => await fixture.MatchStats(user).GetByPlayerAsync(fixture.Gk.Id))
            };

            var outcomes = new List<string>();
            foreach (var (name, call) in calls)
            {
                try
                {
                    await call();
                    outcomes.Add($"{name}=OK");
                }
                catch (UnauthorizedAccessException)
                {
                    outcomes.Add($"{name}=Refusé");
                }
                catch (Exception ex)
                {
                    outcomes.Add($"{name}=AUTRE({ex.GetType().Name})");
                    failures.Add($"{role} / {name} : {ex.GetType().Name} — {ex.Message}");
                }
            }

            table.Add($"| {Labels.RoleLabel(role)} | {string.Join(", ", outcomes)} |");
        }

        foreach (var role in Enum.GetValues<UserRole>())
            table.Should().Contain(t => t.Contains(Labels.RoleLabel(role)));

        failures.Should().BeEmpty(
            "aucune exception autre qu'UnauthorizedAccessException ne doit sortir des services");
    }

    [Fact]
    public async Task Player_CannotReadOtherPlayerProfileOrBenchmark()
    {
        await using var fixture = await RoleJourneyFixture.CreateAsync();

        var profile = async () => await fixture.Players(fixture.PlayerUser)
            .GetProfileAsync(fixture.St.Id);
        await profile.Should().ThrowAsync<UnauthorizedAccessException>();

        var benchmark = async () => await fixture.Benchmark(fixture.PlayerUser)
            .GetAsync(fixture.St.Id);
        await benchmark.Should().ThrowAsync<UnauthorizedAccessException>();

        // Le coach des gardiens ne lit pas le benchmark d'un attaquant
        var coachBenchmark = async () => await fixture.Benchmark(fixture.GkCoach)
            .GetAsync(fixture.St.Id);
        await coachBenchmark.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}

// Le tableau ROLES_ET_PERMISSIONS.md doit rester genere a l'identique
public sealed class RolesPermissionsDocTests
{
    [Fact]
    public void RolesDoc_MatchesPermissionService()
    {
        var permissions = new PermissionService();
        var perms = Enum.GetValues<Permission>().ToList();

        var lines = new List<string>
        {
            "| Rôle | Portée postes | " + string.Join(" | ", perms.Select(p => p.ToString())) + " |",
            "|---|---|" + string.Concat(Enumerable.Repeat("---:|", perms.Count))
        };
        foreach (var role in Enum.GetValues<UserRole>())
        {
            var allowed = permissions.AllowedPositions(role);
            var scope = allowed.Count == 8 ? "Tous"
                : allowed.Count == 0 ? "Soi-même"
                : string.Join(", ", allowed.OrderBy(p => p).Select(Labels.Position));
            lines.Add($"| {Labels.RoleLabel(role)} | {scope} | "
                      + string.Join(" | ", perms.Select(p => permissions.Can(role, p) ? "✓" : "—"))
                      + " |");
        }
        var expected = string.Join("\n", lines);

        var root = FindRepoRoot();
        var path = Path.Combine(root, "docs", "ROLES_ET_PERMISSIONS.md");
        File.Exists(path).Should().BeTrue("le fichier docs/ROLES_ET_PERMISSIONS.md doit exister");
        var content = File.ReadAllText(path).Replace("\r\n", "\n");
        var start = content.IndexOf("<!-- GENERATED:START -->", StringComparison.Ordinal);
        var end = content.IndexOf("<!-- GENERATED:END -->", StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0);
        end.Should().BeGreaterThan(start);
        var actual = content[(start + "<!-- GENERATED:START -->".Length)..end].Trim();

        actual.Should().Be(expected,
            "régénérez le bloc du tableau dans docs/ROLES_ET_PERMISSIONS.md à partir de PermissionService");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vision.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Racine du dépôt introuvable.");
    }
}

// ===== Fixture : base temporaire avec un utilisateur par role =====

public sealed class RoleJourneyFixture : IAsyncDisposable
{
    private static readonly DateTime Today = DateTime.Today;
    private readonly string _path;
    private readonly DbContextOptions<VisionDbContext> _options;
    private TestDbFactory Factory { get; }
    public Dictionary<UserRole, User> UsersByRole { get; } = [];
    public User PlayerUser => UsersByRole[UserRole.Player];
    public User GkCoach => UsersByRole[UserRole.GoalkeeperCoach];
    public Player Gk { get; private set; } = null!;
    public Player St { get; private set; } = null!;

    private RoleJourneyFixture(string path, DbContextOptions<VisionDbContext> options)
    {
        _path = path;
        _options = options;
        Factory = new TestDbFactory(options);
    }

    public static async Task<RoleJourneyFixture> CreateAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vision-journey-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<VisionDbContext>()
            .UseSqlite($"Data Source={path}").Options;
        var fixture = new RoleJourneyFixture(path, options);
        await using var db = fixture.NewDb();
        await db.Database.EnsureCreatedAsync();

        var usernames = new Dictionary<UserRole, string>
        {
            [UserRole.Admin] = "admin",
            [UserRole.President] = "president",
            [UserRole.VicePresident] = "vp",
            [UserRole.HeadCoach] = "coach",
            [UserRole.GoalkeeperCoach] = "coach.gardiens",
            [UserRole.DefenderCoach] = "coach.defense",
            [UserRole.MidfieldCoach] = "coach.milieu",
            [UserRole.AttackerCoach] = "coach.attaque",
            [UserRole.FitnessCoach] = "prepa",
            [UserRole.Doctor] = "medecin",
            [UserRole.Scout] = "scout",
            [UserRole.Analyst] = "analyste",
            [UserRole.Player] = "joueur.gk"
        };

        var club = new Club { Name = "Académie Horizon", Country = "Cameroun", City = "Yaoundé", Level = ClubLevel.Academy };
        fixture.Gk = MkPlayer("Jean", "Gardien", Position.Goalkeeper, 20, club);
        fixture.St = MkPlayer("Paul", "Buteur", Position.Striker, 22, club);
        var cb = MkPlayer("Marc", "Central", Position.CentreBack, 25, club);
        db.Clubs.Add(club);
        db.Players.AddRange(fixture.Gk, fixture.St, cb);

        foreach (var (role, username) in usernames)
        {
            var user = new User
            {
                Username = username, DisplayName = username, Role = role,
                PasswordHash = "x", IsActive = true,
                PlayerId = role == UserRole.Player ? fixture.Gk.Id : null
            };
            fixture.UsersByRole[role] = user;
            db.Users.Add(user);
        }
        var admin = fixture.UsersByRole[UserRole.Admin];

        foreach (var player in new[] { fixture.Gk, fixture.St })
        {
            for (var i = 0; i < 3; i++)
            {
                db.Evaluations.Add(new Evaluation
                {
                    PlayerId = player.Id,
                    EvaluatorId = admin.Id,
                    Date = Today.AddDays(-30 * (2 - i)),
                    Context = EvaluationContext.Match,
                    Scores = Enum.GetValues<AttributeKey>()
                        .Select(a => new EvaluationScore { Attribute = a, Value = 70 })
                        .ToList()
                });
            }
            for (var i = 0; i < 5; i++)
            {
                db.MatchStats.Add(new MatchStat
                {
                    PlayerId = player.Id, Date = Today.AddDays(-7 * i - 1),
                    Opponent = "Adv", Competition = "Championnat", MinutesPlayed = 90,
                    Goals = player.PrimaryPosition == Position.Striker ? 1 : 0,
                    Assists = 1, PassesAttempted = 40, PassesCompleted = 32,
                    Saves = 4, GoalsConceded = 1, Rating = 7.0
                });
            }
        }

        db.Injuries.Add(new Injury
        {
            PlayerId = fixture.St.Id, Type = "Entorse", BodyPart = "Cheville",
            Severity = InjurySeverity.Moderate, StartDate = Today.AddDays(-10),
            ExpectedReturn = Today.AddDays(10), ActualReturn = null
        });
        db.Contracts.Add(new Contract
        {
            PlayerId = fixture.Gk.Id, ClubId = club.Id, StartDate = Today.AddYears(-1),
            EndDate = Today.AddDays(180), AnnualSalary = 12_000_000m, ReleaseClause = 60_000_000m
        });
        db.CareerGoals.Add(new CareerGoal
        {
            PlayerId = fixture.Gk.Id, Title = "Devenir titulaire", Category = GoalCategory.Sporting,
            TargetDate = Today.AddMonths(6), Progress = 40, Status = GoalStatus.InProgress
        });

        var lineup = new Lineup
        {
            Name = "Onze du parcours", FormationCode = FormationCode.Four442,
            Status = LineupStatus.Published, CreatedById = admin.Id,
            CreatedAt = Today.AddDays(-1), PublishedAt = Today.AddDays(-1)
        };
        for (var i = 0; i < 11; i++)
        {
            lineup.Slots.Add(new LineupSlot
            {
                SlotIndex = i,
                SlotPosition = (Position)(i % 8),
                PlayerId = i == 0 ? fixture.Gk.Id : null,
                X = 0.5, Y = 0.5, IsStarter = true, IsCaptain = i == 0
            });
        }
        db.Lineups.Add(lineup);

        var poll = new Poll
        {
            PlayerId = fixture.Gk.Id, Question = "Titulaire ?", CreatedById = admin.Id,
            CreatedAt = Today.AddDays(-2), ClosedAt = Today.AddDays(-1),
            VisibleToPlayer = true, IsAnonymous = false
        };
        poll.Options.Add(new PollOption { Label = "Oui", SortOrder = 0 });
        poll.Options.Add(new PollOption { Label = "Non", SortOrder = 1 });
        db.Polls.Add(poll);
        db.TrainingSessions.Add(new TrainingSession
        {
            Date = Today.AddDays(1), Type = TrainingType.Technical, Title = "Prises de balle",
            CoachId = admin.Id, TargetPositions = "Goalkeeper"
        });

        await db.SaveChangesAsync();
        return fixture;
    }

    private static Player MkPlayer(string first, string last, Position position, int age, Club club) => new()
    {
        FirstName = first, LastName = last,
        DateOfBirth = Today.AddYears(-age).AddDays(-30),
        Nationality = "Camerounaise", HeightCm = 182, WeightKg = 78,
        PreferredFoot = Foot.Right, PrimaryPosition = position, CurrentClubId = club.Id,
        Status = PlayerStatus.Tracked, CreatedAt = DateTime.UtcNow
    };

    public VisionDbContext NewDb() => new(_options);

    public PlayerService Players(User user) => new(Factory, new ScoringAdapter(),
        new FakeSettings(), new FakeCurrentUser(user), new FakeAudit());

    public TalentDetectionService Talent(User user) => new(Factory, new ScoringAdapter(),
        new FakeSettings(), new FakeCurrentUser(user));

    public InjuryService Injuries(User user) => new(Factory, new FakeCurrentUser(user));

    public CareerService Career(User user) => new(Factory, new FakeCurrentUser(user));

    public VideoService Videos(User user) => new(Factory, new FakeCurrentUser(user),
        new FakeFfmpeg(), new FakeAudit(), new FakeAppSettings());

    public NotificationService Notifications(User user) => new(Factory, new FakeCurrentUser(user));

    public LineupService Lineups(User user) => new(Factory, new FakeCurrentUser(user),
        new ScoringAdapter(), new FakeSettings());

    public PollService Polls(User user) => new(Factory, new FakeCurrentUser(user));

    public BenchmarkService Benchmark(User user) => new(Factory, new FakeCurrentUser(user),
        new ScoringAdapter(), new FakeSettings(), new Vision.Application.Benchmark.PeerBenchmarkService());

    public ActivityService Activity(User user) => new(Factory, new FakeCurrentUser(user));

    public MatchStatService MatchStats(User user) => new(Factory, new FakeCurrentUser(user));

    public async ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        await Task.Delay(10);
        try { File.Delete(_path); } catch { /* nettoyage au mieux */ }
    }

    private sealed class TestDbFactory(DbContextOptions<VisionDbContext> options)
        : IDbContextFactory<VisionDbContext>
    {
        public VisionDbContext CreateDbContext() => new(options);
        public Task<VisionDbContext> CreateDbContextAsync(CancellationToken ct = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class ScoringAdapter : IScoringEngine
    {
        private readonly ScoringEngine _engine = new();
        public ScoreResult Compute(PlayerScoringInput input, ScoringConfig config) =>
            _engine.Compute(input, config);
    }

    private sealed class FakeSettings : ISettingsService
    {
        public Task<ScoringConfig> GetConfigAsync() => Task.FromResult(DefaultScoringConfig.Create());
        public Task SaveConfigAsync(ScoringConfig config) => Task.CompletedTask;
        public Task ResetToDefaultAsync() => Task.CompletedTask;
    }

    private sealed class FakeAudit : IAuditLogService
    {
        public Task LogAsync(Guid userId, string action, string entityType, string? entityId = null) =>
            Task.CompletedTask;
    }

    private sealed class FakeAppSettings : IAppSettingService
    {
        public Task<string?> GetAsync(Guid userId, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(null);
        public Task SetAsync(Guid userId, string key, string value, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeFfmpeg : IFfmpegService
    {
        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
        public Task<string?> GetExecutablePathAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(null);
        public Task<double?> GetDurationAsync(string filePath, CancellationToken cancellationToken = default) =>
            Task.FromResult<double?>(null);
        public Task CreateThumbnailAsync(string inputPath, string outputPath, double atSeconds,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ExtractFrameAsync(string inputPath, string outputPath, double atSeconds,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CutAsync(string inputPath, string outputPath, double startSec, double endSec,
            IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task ConvertToMp4Async(string inputPath, string outputPath,
            IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}

public sealed class FakeCurrentUser(User user) : ICurrentUserContext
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
