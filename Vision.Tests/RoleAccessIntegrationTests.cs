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

namespace Vision.Tests;

public sealed class RoleAccessIntegrationTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly IDbContextFactory<VisionDbContext> _factory;

    public RoleAccessIntegrationTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<VisionDbContext>()
            .UseSqlite(_connection)
            .Options;
        _factory = new TestDbFactory(options);
        using var db = _factory.CreateDbContext();
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task Player_role_only_gets_own_player()
    {
        var (playerA, playerB) = await SeedTwoPlayersAsync();
        var user = new FakeCurrentUser(new User
        {
            Id = Guid.NewGuid(), Username = "joueur.a", DisplayName = "Joueur A",
            Role = UserRole.Player, PlayerId = playerA.Id
        });

        var service = CreatePlayerService(user);
        var list = await service.GetListAsync(new PlayerFilter());

        list.Should().ContainSingle();
        list[0].Id.Should().Be(playerA.Id);
        await FluentActions.Invoking(() => service.GetProfileAsync(playerB.Id))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Doctor_cannot_receive_contract_amounts()
    {
        var (playerA, _) = await SeedTwoPlayersAsync();
        await SeedContractAsync(playerA.Id, 12_000_000m, 50_000_000m);

        var doctor = new FakeCurrentUser(new User
        {
            Id = Guid.NewGuid(), Username = "medecin", DisplayName = "Médecin",
            Role = UserRole.Doctor
        });

        var service = new CareerService(_factory, doctor);

        await FluentActions.Invoking(() => service.GetContractsAsync(playerA.Id))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        var admin = new FakeCurrentUser(new User
        {
            Id = Guid.NewGuid(), Username = "admin", DisplayName = "Admin",
            Role = UserRole.Admin
        });
        var adminService = new CareerService(_factory, admin);
        var contracts = await adminService.GetContractsAsync(playerA.Id);
        contracts.Should().ContainSingle();
        contracts[0].AnnualSalary.Should().Be(12_000_000m);
    }

    [Fact]
    public async Task GoalkeeperCoach_does_not_see_attackers_in_talent_detection()
    {
        await SeedTwoPlayersAsync(); // includes goalkeeper and striker
        var coach = new FakeCurrentUser(new User
        {
            Id = Guid.NewGuid(), Username = "coach.gardiens", DisplayName = "Coach GB",
            Role = UserRole.GoalkeeperCoach
        });

        var service = new TalentDetectionService(_factory, new ScoringEngine(), new FakeSettingsService(), coach);
        var result = await service.SearchAsync(new TalentSearchCriteria());

        result.Should().OnlyContain(r => r.Player.PrimaryPosition == Position.Goalkeeper);
    }

    private PlayerService CreatePlayerService(FakeCurrentUser user) =>
        new(_factory, new ScoringEngine(), new FakeSettingsService(), user, new NoopAuditLogService());

    private async Task<(Player A, Player B)> SeedTwoPlayersAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var club = new Club { Name = "FC Test", City = "Yaoundé", Country = "Cameroun", Level = ClubLevel.Professional };
        db.Clubs.Add(club);
        var a = new Player
        {
            FirstName = "Albert", LastName = "Gardien", DateOfBirth = DateTime.Today.AddYears(-20),
            Nationality = "Camerounaise", HeightCm = 185, WeightKg = 78, PreferredFoot = Foot.Right,
            PrimaryPosition = Position.Goalkeeper, CurrentClubId = club.Id, Status = PlayerStatus.Tracked
        };
        var b = new Player
        {
            FirstName = "Boris", LastName = "Buteur", DateOfBirth = DateTime.Today.AddYears(-22),
            Nationality = "Camerounaise", HeightCm = 180, WeightKg = 75, PreferredFoot = Foot.Right,
            PrimaryPosition = Position.Striker, CurrentClubId = club.Id, Status = PlayerStatus.Tracked
        };
        db.Players.AddRange(a, b);
        await db.SaveChangesAsync();
        return (a, b);
    }

    private async Task SeedContractAsync(Guid playerId, decimal salary, decimal clause)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var player = await db.Players.FirstAsync(p => p.Id == playerId);
        db.Contracts.Add(new Contract
        {
            PlayerId = playerId,
            ClubId = player.CurrentClubId!.Value,
            StartDate = DateTime.Today.AddYears(-1),
            EndDate = DateTime.Today.AddYears(2),
            AnnualSalary = salary,
            ReleaseClause = clause
        });
        await db.SaveChangesAsync();
    }

    public void Dispose() => _connection.Dispose();

    private sealed class TestDbFactory : IDbContextFactory<VisionDbContext>
    {
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory(DbContextOptions<VisionDbContext> options) => _options = options;
        public VisionDbContext CreateDbContext() => new(_options);
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public Task<ScoringConfig> GetConfigAsync() => Task.FromResult(DefaultScoringConfig.Create());
        public Task SaveConfigAsync(ScoringConfig config) => Task.CompletedTask;
        public Task ResetToDefaultAsync() => Task.CompletedTask;
    }

    private sealed class NoopAuditLogService : IAuditLogService
    {
        public Task LogAsync(Guid userId, string action, string entityType, string? entityId = null) => Task.CompletedTask;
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
