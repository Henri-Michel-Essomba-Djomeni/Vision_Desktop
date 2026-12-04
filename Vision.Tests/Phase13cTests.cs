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

namespace Vision.Tests;

public class Phase13cTests
{
    [Fact]
    public void Role_labels_are_in_french()
    {
        Labels.RoleLabel(UserRole.Admin).Should().Be("Administrateur");
        Labels.RoleLabel(UserRole.President).Should().Be("Président");
        Labels.RoleLabel(UserRole.VicePresident).Should().Be("Vice-président");
        Labels.RoleLabel(UserRole.HeadCoach).Should().Be("Entraîneur principal");
        Labels.RoleLabel(UserRole.GoalkeeperCoach).Should().Be("Entraîneur des gardiens");
        Labels.RoleLabel(UserRole.DefenderCoach).Should().Be("Entraîneur des défenseurs");
        Labels.RoleLabel(UserRole.MidfieldCoach).Should().Be("Entraîneur du milieu");
        Labels.RoleLabel(UserRole.AttackerCoach).Should().Be("Entraîneur des attaquants");
        Labels.RoleLabel(UserRole.FitnessCoach).Should().Be("Préparateur physique");
        Labels.RoleLabel(UserRole.Doctor).Should().Be("Médecin");
        Labels.RoleLabel(UserRole.Scout).Should().Be("Recruteur");
        Labels.RoleLabel(UserRole.Analyst).Should().Be("Analyste");
        Labels.RoleLabel(UserRole.Player).Should().Be("Joueur");
    }

    [Theory]
    [InlineData(UserRole.Admin, true, true, true)]
    [InlineData(UserRole.Doctor, true, false, false)]
    [InlineData(UserRole.FitnessCoach, true, false, false)]
    [InlineData(UserRole.HeadCoach, true, false, false)]
    [InlineData(UserRole.President, true, false, false)]
    [InlineData(UserRole.Scout, false, false, false)]
    public void MenuProvider_shows_medical_users_settings_by_role(UserRole role, bool medical, bool users, bool settings)
    {
        var menu = MenuProvider.GetMenu(role, new PermissionService());
        var keys = menu.Select(m => m.Key).ToHashSet();
        keys.Contains("medical").Should().Be(medical);
        keys.Contains("users").Should().Be(users);
        keys.Contains("settings").Should().Be(settings);
    }

    [Fact]
    public void MenuProvider_player_has_reduced_menu()
    {
        var menu = MenuProvider.GetMenu(UserRole.Player, new PermissionService());
        menu.Select(m => m.Key).Should().Equal("my-space", "my-matches", "my-goals");
    }

    [Fact]
    public async Task UserService_creates_user_and_audits_role_change()
    {
        await using var fixture = await UserServiceFixture.CreateAsync();
        var admin = fixture.CreateContext(UserRole.Admin);
        var service = fixture.CreateService(admin);

        var id = await service.CreateAsync(new CreateUserRequest(
            "nouveau", "Nouveau User", "Password123!", UserRole.Scout, null, "n@club.cm", null));

        var users = await service.GetAllAsync();
        users.Should().Contain(u => u.Id == id && u.Username == "nouveau" && u.Role == UserRole.Scout);

        await service.ChangeRoleAsync(id, UserRole.Analyst);

        users = await service.GetAllAsync();
        users.Should().Contain(u => u.Id == id && u.Role == UserRole.Analyst);
        fixture.Audit.Entries.Should().Contain(e => e.Action == "ChangeRole" && e.EntityType == "User" && e.EntityId!.Contains(id.ToString()));
    }

    [Fact]
    public async Task UserService_refuses_non_admin()
    {
        await using var fixture = await UserServiceFixture.CreateAsync();
        var scout = fixture.CreateContext(UserRole.Scout);
        var service = fixture.CreateService(scout);

        await FluentActions.Invoking(() => service.GetAllAsync())
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Invoking(() => service.CreateAsync(new CreateUserRequest(
                "x", "X", "Password123!", UserRole.Scout, null, null, null)))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    private sealed class UserServiceFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public IDbContextFactory<VisionDbContext> Factory { get; }
        public FakeAuditLogService Audit { get; } = new();

        private UserServiceFixture(SqliteConnection connection, IDbContextFactory<VisionDbContext> factory)
        {
            _connection = connection;
            Factory = factory;
        }

        public static async Task<UserServiceFixture> CreateAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<VisionDbContext>().UseSqlite(connection).Options;
            var factory = new TestDbFactory(options);
            await using var db = await factory.CreateDbContextAsync();
            await db.Database.EnsureCreatedAsync();
            return new UserServiceFixture(connection, factory);
        }

        public FakeCurrentUser CreateContext(UserRole role) => new(new User
        {
            Id = Guid.NewGuid(), Username = role.ToString().ToLower(), DisplayName = "Test",
            Role = role, IsActive = true
        });

        public UserService CreateService(FakeCurrentUser user) => new(Factory, user, Audit, new FakeAuthService());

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

    private sealed class FakeAuthService : IAuthService
    {
        public Task<User?> LoginAsync(string username, string password) => Task.FromResult<User?>(null);
        public string Hash(string password) => "HASH:" + password;
        public bool Verify(string password, string hash) => hash == "HASH:" + password;
        public Task ChangePasswordAsync(Guid userId, string oldPassword, string newPassword) => Task.CompletedTask;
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
