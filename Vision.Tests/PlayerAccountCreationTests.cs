using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Services;

namespace Vision.Tests;

public sealed class PlayerAccountCreationTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly IDbContextFactory<VisionDbContext> _factory;

    public PlayerAccountCreationTests()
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
    public async Task Creates_accounts_idempotently_without_overwriting_and_never_stores_plaintext()
    {
        var club = await SeedClubAsync();
        var jean = await SeedPlayerAsync(club, "Jean", "Dupont", Position.Striker);
        var luc = await SeedPlayerAsync(club, "Luc", "Martin", Position.Goalkeeper);

        // Compte existant pour Jean : il ne doit jamais etre ecrase
        var existing = new User
        {
            Username = "joueur.jean.dupont.1",
            DisplayName = "Compte existant",
            PasswordHash = "$2a$11$existing-hash",
            Role = UserRole.Player,
            PlayerId = jean.Id
        };
        var admin = new User
        {
            Username = "admin.accounts",
            DisplayName = "Admin",
            PasswordHash = "$2a$11$admin-hash",
            Role = UserRole.Admin
        };
        await PersistUsersAsync(existing, admin);

        var audit = new AuditLogService(_factory);
        var auth = new AuthService(_factory, audit);
        var service = new UserService(_factory, new FakeCurrentUser(admin), audit, auth);

        var result = await service.CreateMissingPlayerAccountsAsync();

        result.CreatedCount.Should().Be(1);
        result.SkippedCount.Should().Be(1);
        var credential = result.Accounts.Should().ContainSingle().Subject;
        credential.PlayerId.Should().Be(luc.Id);
        credential.Username.Should().Be("joueur.luc.martin.1");
        credential.TemporaryPassword.Should().HaveLength(10);

        await using (var db = await _factory.CreateDbContextAsync())
        {
            var created = await db.Users.SingleAsync(u => u.PlayerId == luc.Id);
            created.Role.Should().Be(UserRole.Player);
            created.MustChangePassword.Should().BeTrue();
            created.IsActive.Should().BeTrue();

            // Le mot de passe n'est jamais stocké en clair : c'est un hash BCrypt
            created.PasswordHash.Should().NotBe(credential.TemporaryPassword);
            created.PasswordHash.Should().StartWith("$2");
            auth.Verify(credential.TemporaryPassword, created.PasswordHash).Should().BeTrue();

            // Le compte existant est intact
            var untouched = await db.Users.SingleAsync(u => u.Id == existing.Id);
            untouched.PasswordHash.Should().Be("$2a$11$existing-hash");
            // admin + compte existant + nouveau compte
            (await db.Users.CountAsync()).Should().Be(3);
        }

        // Deuxieme appel : idempotent, aucun nouveau compte
        var again = await service.CreateMissingPlayerAccountsAsync();
        again.CreatedCount.Should().Be(0);
        again.SkippedCount.Should().Be(2);

        await using (var db = await _factory.CreateDbContextAsync())
        {
            (await db.Users.CountAsync()).Should().Be(3);
            (await db.AuditLogs.CountAsync(a => a.Action == "CreatePlayerAccounts"))
                .Should().BeGreaterThanOrEqualTo(1);
        }
    }

    private async Task PersistUsersAsync(params User[] users)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.Users.AddRange(users);
        await db.SaveChangesAsync();
    }

    private async Task<Club> SeedClubAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var club = new Club { Name = "FC Test", City = "Yaoundé", Country = "Cameroun", Level = ClubLevel.Professional };
        db.Clubs.Add(club);
        await db.SaveChangesAsync();
        return club;
    }

    private async Task<Player> SeedPlayerAsync(Club club, string firstName, string lastName, Position position)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var player = new Player
        {
            FirstName = firstName,
            LastName = lastName,
            DateOfBirth = DateTime.Today.AddYears(-22),
            Nationality = "Camerounaise",
            HeightCm = 180,
            WeightKg = 75,
            PreferredFoot = Foot.Right,
            PrimaryPosition = position,
            CurrentClubId = club.Id,
            Status = PlayerStatus.InSquad
        };
        db.Players.Add(player);
        await db.SaveChangesAsync();
        return player;
    }

    public void Dispose() => _connection.Dispose();

    private sealed class TestDbFactory : IDbContextFactory<VisionDbContext>
    {
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory(DbContextOptions<VisionDbContext> options) => _options = options;
        public VisionDbContext CreateDbContext() => new(_options);
    }

    private sealed class FakeCurrentUser : ICurrentUserContext
    {
        private readonly PermissionService _permissions = new();

        public FakeCurrentUser(User user) => CurrentUser = user;

        public User? CurrentUser { get; }
        public bool IsAuthenticated => CurrentUser != null;
        public Guid UserId => CurrentUser?.Id ?? Guid.Empty;
        public UserRole Role => CurrentUser?.Role ?? UserRole.Scout;
        public Guid? PlayerId => CurrentUser?.PlayerId;
        public bool Can(Permission permission) => CurrentUser != null && _permissions.Can(CurrentUser.Role, permission);
        public IReadOnlySet<Position> AllowedPositions() =>
            CurrentUser != null ? _permissions.AllowedPositions(CurrentUser.Role) : new HashSet<Position>();
        public event EventHandler? Changed;
        public void SetUser(User? user)
        {
            _ = user;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
