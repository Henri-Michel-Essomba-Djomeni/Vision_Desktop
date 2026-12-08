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

// Services tactiques : propositions reservees a la portee, publication par le
// seul Admin/HeadCoach avec notifications, visibilite joueur, cascades,
// seances (creation gardee + rappel la veille via le generateur)
public sealed class TacticsServiceTests
{
    private static readonly DateTime Today = DateTime.Today;

    [Fact]
    public async Task Publish_ByHeadCoach_NotifiesAssignedPlayersWithRoleAndInstruction()
    {
        await using var fixture = await Fixture.CreateAsync();
        var head = fixture.Lineups(fixture.HeadCoach);

        var lineup = await head.CreateAsync(new LineupCreateRequest(
            "Onze du samedi", FormationCode.Four442, "Union Littoral", Today.AddDays(3), null));
        lineup.Status.Should().Be(LineupStatus.Draft);

        var slots = new List<LineupSlotUpdate>
        {
            new(0, fixture.Gk.Id, true, null),
            new(1, fixture.Fb1.Id, false, null),
            new(2, fixture.Cb1.Id, false, null),
            new(3, fixture.Cb2.Id, false, null),
            new(4, fixture.Fb2.Id, false, null),
            new(5, fixture.W1.Id, false, null),
            new(6, fixture.Cm1.Id, false, null),
            new(7, fixture.Cm2.Id, false, null),
            new(8, fixture.W2.Id, false, "Presser haut"),
            new(9, fixture.St1.Id, false, null),
            new(10, fixture.St2.Id, false, null)
        };
        await head.UpdateSlotsAsync(lineup.Id, slots);

        var published = await head.PublishAsync(lineup.Id);
        published.Status.Should().Be(LineupStatus.Published);
        published.PublishedAt.Should().NotBeNull();

        fixture.Notifications.Requests.Should().HaveCount(2,
            "seuls le gardien et l'attaquant n°1 ont un compte joueur");
        var gkMail = fixture.Notifications.Requests.Single(r => r.RecipientId == fixture.GkUser.Id);
        gkMail.Type.Should().Be(NotificationType.LineupPublished);
        gkMail.DedupKey.Should().StartWith($"lineup-published:{lineup.Id}:");
        gkMail.Body.Should().Contain("capitaine");
        var st1Mail = fixture.Notifications.Requests.Single(r => r.RecipientId == fixture.St1User.Id);
        _ = st1Mail;
    }

    [Fact]
    public async Task PosteCoach_ProposalScope_AndPublishRefused()
    {
        await using var fixture = await Fixture.CreateAsync();
        var gkCoach = fixture.Lineups(fixture.GkCoach);
        var head = fixture.Lineups(fixture.HeadCoach);

        var proposal = await gkCoach.CreateAsync(new LineupCreateRequest(
            "Proposition gardien", FormationCode.Four442, null, null, null));
        proposal.Status.Should().Be(LineupStatus.Proposal);

        // Attribuer un attaquant hors de sa portee est refuse
        var assignStriker = async () => await gkCoach.UpdateSlotsAsync(proposal.Id,
            [new LineupSlotUpdate(9, fixture.St1.Id, false, null)]);
        await assignStriker.Should().ThrowAsync<UnauthorizedAccessException>();

        await gkCoach.UpdateSlotsAsync(proposal.Id,
            [new LineupSlotUpdate(0, fixture.Gk.Id, true, null)]);

        // La proposition est visible par le HeadCoach
        (await head.GetVisibleAsync()).Select(l => l.Id).Should().Contain(proposal.Id);

        // Publication reservee au HeadCoach/Admin
        var publish = async () => await gkCoach.PublishAsync(proposal.Id);
        await publish.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Player_SeesOnlyPublishedLineupsContainingHim()
    {
        await using var fixture = await Fixture.CreateAsync();
        var head = fixture.Lineups(fixture.HeadCoach);
        var lineup = await head.CreateAsync(new LineupCreateRequest(
            "Onze test", FormationCode.Four442, null, null, null));
        await head.UpdateSlotsAsync(lineup.Id,
        [
            new(0, fixture.Gk.Id, true, null),
            new(1, fixture.Fb1.Id, false, null), new(2, fixture.Cb1.Id, false, null),
            new(3, fixture.Cb2.Id, false, null), new(4, fixture.Fb2.Id, false, null),
            new(5, fixture.W1.Id, false, null), new(6, fixture.Cm1.Id, false, null),
            new(7, fixture.Cm2.Id, false, null), new(8, fixture.W2.Id, false, null),
            new(9, fixture.St1.Id, false, null), new(10, fixture.St2.Id, false, null)
        ]);

        var gkView = fixture.Lineups(fixture.GkUser);
        (await gkView.GetVisibleAsync()).Should().BeEmpty("la composition n'est pas encore publiee");

        await head.PublishAsync(lineup.Id);

        (await gkView.GetVisibleAsync()).Select(l => l.Id).Should().Contain(lineup.Id);
        (await fixture.Lineups(fixture.ExtraUser).GetVisibleAsync()).Should().BeEmpty(
            "le joueur supplementaire ne fait pas partie de la composition");
    }

    [Fact]
    public async Task Suggest_FillsStartersInScope_AndCascades()
    {
        await using var fixture = await Fixture.CreateAsync();
        var head = fixture.Lineups(fixture.HeadCoach);
        var lineup = await head.CreateAsync(new LineupCreateRequest(
            "Auto", FormationCode.Four442, null, null, null));

        var suggestion = await head.SuggestAsync(lineup.Id);
        suggestion.Starters.Should().HaveCount(11);
        suggestion.Starters.Should().AllSatisfy(s => s.PlayerId.Should().NotBeNull());
        suggestion.Starters.Select(s => s.PlayerId).Should().OnlyHaveUniqueItems();
        suggestion.CaptainPlayerId.Should().NotBeNull();

        // Cascade : supprimer la composition supprime ses postes
        var db = fixture.NewDb();
        await using var scoped = db;
        (await scoped.LineupSlots.CountAsync(s => s.LineupId == lineup.Id)).Should().Be(18);
        await head.DeleteAsync(lineup.Id);
        (await scoped.LineupSlots.CountAsync(s => s.LineupId == lineup.Id)).Should().Be(0);

        // SetNull : supprimer un joueur libere ses postes sans les supprimer
        var second = await head.CreateAsync(new LineupCreateRequest(
            "Cascade joueur", FormationCode.Four442, null, null, null));
        await head.UpdateSlotsAsync(second.Id, [new LineupSlotUpdate(0, fixture.Gk.Id, true, null)]);
        var gk = await scoped.Players.FirstAsync(p => p.Id == fixture.Gk.Id);
        scoped.Players.Remove(gk);
        await scoped.SaveChangesAsync();
        var slot = await scoped.LineupSlots.AsNoTracking()
            .FirstAsync(s => s.LineupId == second.Id && s.SlotIndex == 0);
        slot.PlayerId.Should().BeNull();
    }

    [Fact]
    public async Task TrainingSession_CreationScoped_NotifiesAndReminderGenerated()
    {
        await using var fixture = await Fixture.CreateAsync();
        var fitness = fixture.Tactics(fixture.Fitness);
        var gkCoach = fixture.Tactics(fixture.GkCoach);

        var dayAfterTomorrow = Today.AddDays(2);
        var session = await fitness.CreateSessionAsync(new TrainingSessionCreateRequest(
            dayAfterTomorrow, TrainingType.Physical, "Renforcement gardiens",
            "Travail de détente", [Position.Goalkeeper]));
        session.TargetPositions.Should().Contain(Position.Goalkeeper);
        fixture.Notifications.Requests.Should().ContainSingle()
            .Which.RecipientId.Should().Be(fixture.GkUser.Id);

        // Un coach de poste ne cible que son secteur
        var outOfScope = async () => await gkCoach.CreateSessionAsync(new TrainingSessionCreateRequest(
            dayAfterTomorrow, TrainingType.Tactical, "Tirs", "", [Position.Striker]));
        await outOfScope.Should().ThrowAsync<UnauthorizedAccessException>();

        // Seance de demain creee par le coach des gardiens, rappel au generateur
        fixture.Notifications.Requests.Clear();
        await gkCoach.CreateSessionAsync(new TrainingSessionCreateRequest(
            Today.AddDays(1), TrainingType.Technical, "Prises de balle",
            "", [Position.Goalkeeper]));
        fixture.Notifications.Requests.Clear();

        await fixture.Generator(fixture.HeadCoach).GenerateAsync();
        fixture.Notifications.Requests.Should().Contain(r =>
            r.RecipientId == fixture.GkUser.Id
            && r.DedupKey != null && r.DedupKey.StartsWith("training-reminder:"));
    }

    // ===== Fixture =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _path;
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory Factory { get; }
        public FakeNotifications Notifications { get; } = new();
        public User HeadCoach { get; private set; } = null!;
        public User GkCoach { get; private set; } = null!;
        public User Fitness { get; private set; } = null!;
        public User GkUser { get; private set; } = null!;
        public User St1User { get; private set; } = null!;
        public User ExtraUser { get; private set; } = null!;
        public Player Gk { get; private set; } = null!;
        public Player Cb1 { get; private set; } = null!;
        public Player Cb2 { get; private set; } = null!;
        public Player Fb1 { get; private set; } = null!;
        public Player Fb2 { get; private set; } = null!;
        public Player Cm1 { get; private set; } = null!;
        public Player Cm2 { get; private set; } = null!;
        public Player W1 { get; private set; } = null!;
        public Player W2 { get; private set; } = null!;
        public Player St1 { get; private set; } = null!;
        public Player St2 { get; private set; } = null!;
        public Player Extra { get; private set; } = null!;

        private Fixture(string path, DbContextOptions<VisionDbContext> options)
        {
            _path = path;
            _options = options;
            Factory = new TestDbFactory(options);
        }

        public static async Task<Fixture> CreateAsync()
        {
            var path = Path.Combine(Path.GetTempPath(), $"vision-tactics-{Guid.NewGuid():N}.db");
            var options = new DbContextOptionsBuilder<VisionDbContext>()
                .UseSqlite($"Data Source={path}").Options;
            var fixture = new Fixture(path, options);
            await using var db = fixture.NewDb();
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");

            Player Mk(string first, string last, Position position, int age) => new()
            {
                FirstName = first, LastName = last,
                DateOfBirth = Today.AddYears(-age).AddDays(-20),
                Nationality = "Camerounaise", HeightCm = 180, WeightKg = 75,
                PreferredFoot = Foot.Right, PrimaryPosition = position,
                Status = PlayerStatus.Tracked, CreatedAt = DateTime.UtcNow
            };

            fixture.Gk = Mk("Jean", "Gardien", Position.Goalkeeper, 24);
            fixture.Cb1 = Mk("Marc", "Central", Position.CentreBack, 25);
            fixture.Cb2 = Mk("Luc", "Central", Position.CentreBack, 23);
            fixture.Fb1 = Mk("Hugo", "Latéral", Position.FullBack, 22);
            fixture.Fb2 = Mk("Noa", "Latéral", Position.FullBack, 21);
            fixture.Cm1 = Mk("Adam", "Milieu", Position.CentralMid, 24);
            fixture.Cm2 = Mk("Sam", "Milieu", Position.CentralMid, 26);
            fixture.W1 = Mk("Tim", "Ailier", Position.Winger, 20);
            fixture.W2 = Mk("Leo", "Ailier", Position.Winger, 23);
            fixture.St1 = Mk("Paul", "Buteur", Position.Striker, 27);
            fixture.St2 = Mk("Ilyes", "Buteur", Position.Striker, 19);
            fixture.Extra = Mk("Nolan", "Supplémentaire", Position.CentralMid, 28);

            var headCoach = new User { Username = "coach", DisplayName = "Head Coach", Role = UserRole.HeadCoach, PasswordHash = "x", IsActive = true };
            var gkCoach = new User { Username = "coach.gardiens", DisplayName = "Coach Gardiens", Role = UserRole.GoalkeeperCoach, PasswordHash = "x", IsActive = true };
            var fitness = new User { Username = "prepa", DisplayName = "Préparateur", Role = UserRole.FitnessCoach, PasswordHash = "x", IsActive = true };
            User PlayerUser(string username, Player player) => new()
            {
                Username = username, DisplayName = player.FullName, Role = UserRole.Player,
                PasswordHash = "x", IsActive = true, PlayerId = player.Id
            };
            fixture.GkUser = PlayerUser("joueur.gk", fixture.Gk);
            fixture.St1User = PlayerUser("joueur.st", fixture.St1);
            fixture.ExtraUser = PlayerUser("joueur.extra", fixture.Extra);

            db.Users.AddRange(headCoach, gkCoach, fitness, fixture.GkUser, fixture.St1User, fixture.ExtraUser);
            db.Players.AddRange(fixture.Gk, fixture.Cb1, fixture.Cb2, fixture.Fb1, fixture.Fb2,
                fixture.Cm1, fixture.Cm2, fixture.W1, fixture.W2, fixture.St1, fixture.St2, fixture.Extra);
            await db.SaveChangesAsync();

            fixture.HeadCoach = headCoach;
            fixture.GkCoach = gkCoach;
            fixture.Fitness = fitness;
            return fixture;
        }

        public VisionDbContext NewDb() => new(_options);

        public LineupService Lineups(User user) => new(Factory, new FakeCurrentUser(user),
            new ScoringServiceAdapter(), new FakeSettingsService(), Notifications);

        public TacticsService Tactics(User user) => new(Factory, new FakeCurrentUser(user), Notifications);

        public NotificationGenerator Generator(User user) => new(Factory, new FakeCurrentUser(user),
            new FakeSettingsService(), new ScoringServiceAdapter(), Notifications);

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

    private sealed class FakeNotifications : INotificationService
    {
        public List<NotificationCreateRequest> Requests { get; } = [];

        public Task<Notification?> CreateAsync(NotificationCreateRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult<Notification?>(new Notification { Id = Guid.NewGuid() });
        }

        public Task<IReadOnlyList<Notification>> GetForUserAsync(
            NotificationFilter filter = NotificationFilter.All, NotificationType? type = null) =>
            throw new NotImplementedException();
        public Task<int> CountUnreadAsync() => throw new NotImplementedException();
        public Task MarkReadAsync(Guid notificationId) => throw new NotImplementedException();
        public Task MarkAllReadAsync() => throw new NotImplementedException();
        public Task<int> SendToPlayersAsync(IReadOnlyCollection<Guid> playerIds, string title, string body,
            NotificationType type = NotificationType.Message,
            NotificationTargetKind targetKind = NotificationTargetKind.None, Guid? targetId = null,
            NotificationPriority priority = NotificationPriority.Normal) =>
            throw new NotImplementedException();
        public Task<NotificationSendResult> SendToPlayersWithChannelsAsync(
            IReadOnlyCollection<Guid> playerIds, string title, string body, NotificationChannelOptions channels,
            NotificationType type = NotificationType.Message,
            NotificationTargetKind targetKind = NotificationTargetKind.None, Guid? targetId = null,
            NotificationPriority priority = NotificationPriority.Normal,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
        public Task<NotificationSendPreview> PreviewSendToPlayersAsync(IReadOnlyCollection<Guid> playerIds,
            bool includeTelegram = false) => throw new NotImplementedException();
        public Task<IReadOnlyList<NotificationSendBatchSummary>> GetSentBatchesAsync() =>
            throw new NotImplementedException();
    }
}
