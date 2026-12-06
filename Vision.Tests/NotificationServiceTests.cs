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

public sealed class NotificationServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly IDbContextFactory<VisionDbContext> _factory;

    public NotificationServiceTests()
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
    public async Task User_cannot_read_or_mark_another_users_notifications()
    {
        var userA = NewUser("user.a", UserRole.Scout);
        var userB = NewUser("user.b", UserRole.Scout);
        await PersistUsersAsync(userA, userB);

        var serviceB = new NotificationService(_factory, new FakeCurrentUser(userB));
        var created = await serviceB.CreateAsync(new NotificationCreateRequest(
            userB.Id, NotificationType.Message, "Message privé", "Destiné à B"));

        var serviceA = new NotificationService(_factory, new FakeCurrentUser(userA));
        var visible = await serviceA.GetForUserAsync();
        visible.Should().BeEmpty();

        await FluentActions.Invoking(() => serviceA.MarkReadAsync(created!.Id))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task DedupKey_prevents_duplicate_notifications()
    {
        var admin = NewUser("admin", UserRole.Admin);
        await PersistUsersAsync(admin);

        var service = new NotificationService(_factory, new FakeCurrentUser(admin));
        var request = new NotificationCreateRequest(admin.Id, NotificationType.Message, "Titre", "Corps",
            DedupKey: "dedup-1");

        (await service.CreateAsync(request)).Should().NotBeNull();
        (await service.CreateAsync(request)).Should().BeNull();

        await using var db = await _factory.CreateDbContextAsync();
        (await db.Notifications.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task MarkAllRead_marks_every_unread_notification()
    {
        var admin = NewUser("admin", UserRole.Admin);
        await PersistUsersAsync(admin);
        var service = new NotificationService(_factory, new FakeCurrentUser(admin));

        await service.CreateAsync(new NotificationCreateRequest(admin.Id, NotificationType.Message,
            "Un", "Corps", DedupKey: "m-1"));
        await service.CreateAsync(new NotificationCreateRequest(admin.Id, NotificationType.Message,
            "Deux", "Corps", DedupKey: "m-2"));

        (await service.CountUnreadAsync()).Should().Be(2);
        await service.MarkAllReadAsync();

        (await service.CountUnreadAsync()).Should().Be(0);
        (await service.GetForUserAsync(NotificationFilter.Unread)).Should().BeEmpty();

        await using var db = await _factory.CreateDbContextAsync();
        var all = await db.Notifications.Where(n => n.RecipientId == admin.Id).ToListAsync();
        all.Should().OnlyContain(n => n.ReadAt != null);
    }

    [Fact]
    public async Task Goalkeeper_coach_cannot_send_to_an_attacker()
    {
        var club = await SeedClubAsync();
        var goalkeeper = await SeedPlayerAsync(club, "Gardien", Position.Goalkeeper);
        var striker = await SeedPlayerAsync(club, "Buteur", Position.Striker);
        var gkUser = NewUser("gk.player", UserRole.Player, goalkeeper.Id);
        var strikerUser = NewUser("striker.player", UserRole.Player, striker.Id);
        var coach = NewUser("coach.gardiens", UserRole.GoalkeeperCoach);
        await PersistUsersAsync(gkUser, strikerUser, coach);

        var service = new NotificationService(_factory, new FakeCurrentUser(coach));

        await FluentActions.Invoking(() => service.SendToPlayersAsync([striker.Id], "Info", "Corps"))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        var sent = await service.SendToPlayersAsync([goalkeeper.Id], "Info", "Corps");
        sent.Should().Be(1);

        await using var db = await _factory.CreateDbContextAsync();
        var gkNotifications = await db.Notifications.Where(n => n.RecipientId == gkUser.Id).ToListAsync();
        gkNotifications.Should().ContainSingle();
    }

    [Fact]
    public async Task Player_cannot_send_notifications()
    {
        var club = await SeedClubAsync();
        var player = await SeedPlayerAsync(club, "Joueur", Position.Striker);
        var playerUser = NewUser("joueur", UserRole.Player, player.Id);
        await PersistUsersAsync(playerUser);

        var service = new NotificationService(_factory, new FakeCurrentUser(playerUser));

        await FluentActions.Invoking(() => service.SendToPlayersAsync([player.Id], "Info", "Corps"))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Generator_creates_no_contract_alert_for_doctor()
    {
        var club = await SeedClubAsync();
        var player = await SeedPlayerAsync(club, "Sous contrat", Position.Goalkeeper);
        var doctor = NewUser("medecin", UserRole.Doctor);
        var admin = NewUser("admin", UserRole.Admin);
        await PersistUsersAsync(doctor, admin);
        await SeedExpiringContractAsync(player, club);

        var context = new FakeCurrentUser(doctor);
        var service = new NotificationService(_factory, context);
        var generator = new NotificationGenerator(_factory, context, new FakeSettingsService(), new ScoringEngine(), service);

        await generator.GenerateAsync();
        var doctorNotifications = await service.GetForUserAsync();
        doctorNotifications.Should().NotContain(n => n.Type == NotificationType.ContractExpiring);

        // Le meme generateur, pour un role autorise, cree bien l'alerte
        context.SetUser(admin);
        var created = await generator.GenerateAsync();
        created.Should().BeGreaterThan(0);
        var adminNotifications = await service.GetForUserAsync();
        adminNotifications.Should().Contain(n =>
            n.Type == NotificationType.ContractExpiring && n.TargetKind == NotificationTargetKind.Contract);
    }

    [Fact]
    public async Task HeadCoach_can_send_to_any_position()
    {
        var club = await SeedClubAsync();
        var striker = await SeedPlayerAsync(club, "Buteur", Position.Striker);
        var strikerUser = NewUser("striker.head", UserRole.Player, striker.Id);
        var headCoach = NewUser("head.coach", UserRole.HeadCoach);
        await PersistUsersAsync(strikerUser, headCoach);

        var service = new NotificationService(_factory, new FakeCurrentUser(headCoach));
        var sent = await service.SendToPlayersAsync([striker.Id], "Consigne", "Travail devant le but");

        sent.Should().Be(1);
        await using var db = await _factory.CreateDbContextAsync();
        (await db.Notifications.CountAsync(n => n.RecipientId == strikerUser.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Send_rejects_title_over_80_and_body_over_500()
    {
        var club = await SeedClubAsync();
        var player = await SeedPlayerAsync(club, "Limite", Position.Goalkeeper);
        var playerUser = NewUser("limite.player", UserRole.Player, player.Id);
        var headCoach = NewUser("head.limits", UserRole.HeadCoach);
        await PersistUsersAsync(playerUser, headCoach);

        var service = new NotificationService(_factory, new FakeCurrentUser(headCoach));

        await FluentActions.Invoking(() => service.SendToPlayersAsync([player.Id], new string('t', 81), "Corps"))
            .Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Invoking(() => service.SendToPlayersAsync([player.Id], "Titre", new string('b', 501)))
            .Should().ThrowAsync<InvalidOperationException>();

        await using var db = await _factory.CreateDbContextAsync();
        (await db.Notifications.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task History_only_shows_own_sends_except_admin_and_headcoach()
    {
        var club = await SeedClubAsync();
        var striker = await SeedPlayerAsync(club, "ButeurHist", Position.Striker);
        var strikerUser = NewUser("striker.hist", UserRole.Player, striker.Id);
        var doctorA = NewUser("doctor.a", UserRole.Doctor);
        var doctorB = NewUser("doctor.b", UserRole.Doctor);
        var admin = NewUser("admin.hist", UserRole.Admin);
        await PersistUsersAsync(strikerUser, doctorA, doctorB, admin);

        await new NotificationService(_factory, new FakeCurrentUser(doctorA))
            .SendToPlayersAsync([striker.Id], "Message A", "Corps A");
        await new NotificationService(_factory, new FakeCurrentUser(doctorB))
            .SendToPlayersAsync([striker.Id], "Message B", "Corps B");

        var mine = await new NotificationService(_factory, new FakeCurrentUser(doctorA)).GetSentBatchesAsync();
        mine.Should().ContainSingle();
        mine[0].Title.Should().Be("Message A");
        mine[0].SenderId.Should().Be(doctorA.Id);
        mine[0].RecipientCount.Should().Be(1);
        mine[0].ReadCount.Should().Be(0);

        var all = await new NotificationService(_factory, new FakeCurrentUser(admin)).GetSentBatchesAsync();
        all.Should().HaveCount(2);
    }

    private static User NewUser(string username, UserRole role, Guid? playerId = null) => new()
    {
        Id = Guid.NewGuid(),
        Username = username,
        DisplayName = username,
        PasswordHash = "x",
        Role = role,
        PlayerId = playerId
    };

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

    private async Task<Player> SeedPlayerAsync(Club club, string lastName, Position position)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var player = new Player
        {
            FirstName = "Test", LastName = lastName, DateOfBirth = DateTime.Today.AddYears(-22),
            Nationality = "Camerounaise", HeightCm = 180, WeightKg = 75, PreferredFoot = Foot.Right,
            PrimaryPosition = position, CurrentClubId = club.Id, Status = PlayerStatus.InSquad
        };
        db.Players.Add(player);
        await db.SaveChangesAsync();
        return player;
    }

    private async Task SeedExpiringContractAsync(Player player, Club club)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.Contracts.Add(new Contract
        {
            PlayerId = player.Id,
            ClubId = club.Id,
            StartDate = DateTime.Today.AddYears(-1),
            EndDate = DateTime.Today.AddMonths(1)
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
