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

// Activite quotidienne (bornes, jours vides, evenements multiples) et sondages
// (permissions par role et par poste, un vote par votant, resultats et
// consensus, visibilite joueur apres publication, notification de publication)
public sealed class PollsAndActivityTests
{
    private static readonly DateTime Today = DateTime.Today;

    [Fact]
    public async Task Activity_EmptyDays_AndSingleMatchDay()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = fixture.ActivityService(fixture.Admin);

        var range = await service.GetRangeAsync(fixture.GkPlayer.Id, Today.AddDays(-3), Today);

        range.Days.Should().HaveCount(4);
        var matchDay = range.Days.Single(d => d.Date == Today.AddDays(-2));
        matchDay.Matches.Should().Be(1);
        matchDay.Evaluations.Should().Be(2);
        matchDay.ScoreDelta.Should().BeApproximately(2.4, 0.001);
        matchDay.Intensity.Should().Be(4, "1 match + 2 evaluations + variation de niveau");
        range.Days.Single(d => d.Date == Today).Intensity.Should().Be(0);
    }

    [Fact]
    public async Task Activity_FutureEmptyRange_AllZero_AndInvalidRangeThrows()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = fixture.ActivityService(fixture.Admin);

        var range = await service.GetRangeAsync(fixture.GkPlayer.Id, Today.AddDays(10), Today.AddDays(12));
        range.Days.Should().HaveCount(3);
        range.Days.Should().AllSatisfy(d => d.Intensity.Should().Be(0));

        var act = async () => await service.GetRangeAsync(fixture.GkPlayer.Id, Today, Today.AddDays(-1));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Activity_Permissions_OwnAndScopeOnly()
    {
        await using var fixture = await Fixture.CreateAsync();

        var own = await fixture.ActivityService(fixture.GkPlayerUser)
            .GetRangeAsync(fixture.GkPlayer.Id, Today.AddDays(-3), Today);
        own.Days.Should().NotBeEmpty();

        var otherAct = async () => await fixture.ActivityService(fixture.GkPlayerUser)
            .GetRangeAsync(fixture.AttPlayer.Id, Today.AddDays(-3), Today);
        await otherAct.Should().ThrowAsync<UnauthorizedAccessException>();

        var scopeAct = async () => await fixture.ActivityService(fixture.GkCoach)
            .GetRangeAsync(fixture.AttPlayer.Id, Today.AddDays(-3), Today);
        await scopeAct.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Poll_CreateVoteResultsAndConsensus_OneVotePerVoter()
    {
        await using var fixture = await Fixture.CreateAsync();
        var coach = fixture.Polls(fixture.GkCoach);
        var admin = fixture.Polls(fixture.Admin);

        var poll = await coach.CreateAsync(new PollCreateRequest(
            fixture.GkPlayer.Id, "Faut-il le titulariser ?",
            ["Titulariser", "Remplaçant"], null, VisibleToPlayer: false, IsAnonymous: false));
        poll.TotalVotes.Should().Be(0);
        poll.ConsensusText.Should().Be("Aucun vote pour le moment.");

        await coach.VoteAsync(poll.Id, poll.Options[0].Id);
        var doubleVote = async () => await coach.VoteAsync(poll.Id, poll.Options[1].Id);
        await doubleVote.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*déjà voté*");

        await admin.VoteAsync(poll.Id, poll.Options[1].Id);

        var after = (await coach.GetForPlayerAsync(fixture.GkPlayer.Id))
            .Single(p => p.Id == poll.Id);
        after.TotalVotes.Should().Be(2);
        after.Results.Should().Contain(r => r.Label == "Titulariser" && r.Votes == 1 && r.Percent == 50.0);
        after.ConsensusText.Should().Be("1 vote sur 2 pour Titulariser");
        after.MyVoteOptionId.Should().Be(poll.Options[0].Id);
    }

    [Fact]
    public async Task Poll_Permissions_PlayerNeitherCreatesNorVotes_PostScopeRespected()
    {
        await using var fixture = await Fixture.CreateAsync();
        var coach = fixture.Polls(fixture.GkCoach);
        var player = fixture.Polls(fixture.GkPlayerUser);

        var createAsPlayer = async () => await player.CreateAsync(new PollCreateRequest(
            fixture.GkPlayer.Id, "Question ?", ["Oui", "Non"], null, false, false));
        await createAsPlayer.Should().ThrowAsync<UnauthorizedAccessException>();

        var outOfScope = async () => await coach.CreateAsync(new PollCreateRequest(
            fixture.AttPlayer.Id, "Question ?", ["Oui", "Non"], null, false, false));
        await outOfScope.Should().ThrowAsync<UnauthorizedAccessException>();

        var poll = await coach.CreateAsync(new PollCreateRequest(
            fixture.GkPlayer.Id, "Niveau du dernier match ?",
            ["Bon", "Moyen"], null, false, true));
        var voteAsPlayer = async () => await player.VoteAsync(poll.Id, poll.Options[0].Id);
        await voteAsPlayer.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Poll_ClosedPoll_RefusesVotes_AndCanBeDeletedInScopeOnly()
    {
        await using var fixture = await Fixture.CreateAsync();
        var coach = fixture.Polls(fixture.GkCoach);
        var admin = fixture.Polls(fixture.Admin);

        var poll = await coach.CreateAsync(new PollCreateRequest(
            fixture.GkPlayer.Id, "À prolonger ?", ["Oui", "Non"], null, false, false));
        await coach.CloseAsync(poll.Id);

        var voteClosed = async () => await admin.VoteAsync(poll.Id, poll.Options[0].Id);
        await voteClosed.Should().ThrowAsync<InvalidOperationException>().WithMessage("*clôs*");

        var attPoll = await admin.CreateAsync(new PollCreateRequest(
            fixture.AttPlayer.Id, "Titulaire ?", ["Oui", "Non"], null, false, false));
        var deleteOutOfScope = async () => await coach.DeleteAsync(attPoll.Id);
        await deleteOutOfScope.Should().ThrowAsync<UnauthorizedAccessException>();

        await coach.DeleteAsync(poll.Id);
        var remaining = await coach.GetForPlayerAsync(fixture.GkPlayer.Id);
        remaining.Should().NotContain(p => p.Id == poll.Id);
    }

    [Fact]
    public async Task Poll_PlayerVisibility_OnlyVisibleAndClosed_NotifiesOnPublish()
    {
        await using var fixture = await Fixture.CreateAsync();
        var coach = fixture.Polls(fixture.GkCoach);
        var admin = fixture.Polls(fixture.Admin);
        var gkPlayer = fixture.Polls(fixture.GkPlayerUser);

        // Sondage non visible : jamais affiche au joueur, meme clos
        var hidden = await coach.CreateAsync(new PollCreateRequest(
            fixture.GkPlayer.Id, "Interne ?", ["Oui", "Non"], null, VisibleToPlayer: false, IsAnonymous: false));
        await coach.CloseAsync(hidden.Id);
        (await gkPlayer.GetVisibleForCurrentPlayerAsync()).Should().BeEmpty();

        // Sondage visible mais encore ouvert : pas avant la cloture
        var visible = await coach.CreateAsync(new PollCreateRequest(
            fixture.GkPlayer.Id, "Faut-il le titulariser ?", ["Titulariser", "Remplaçant"],
            null, VisibleToPlayer: true, IsAnonymous: true));
        fixture.Notifications.Requests.Should().ContainSingle()
            .Which.RecipientId.Should().Be(fixture.GkPlayerUser.Id);
        fixture.Notifications.Requests[0].Type.Should().Be(NotificationType.PollOpened);
        fixture.Notifications.Requests[0].DedupKey.Should().StartWith("poll-published:");

        (await gkPlayer.GetVisibleForCurrentPlayerAsync()).Should().BeEmpty();

        // Apres cloture : visible avec resultats agreges (aucun votant expose)
        await admin.VoteAsync(visible.Id, visible.Options[0].Id);
        await coach.CloseAsync(visible.Id);
        var seen = await gkPlayer.GetVisibleForCurrentPlayerAsync();
        seen.Should().ContainSingle().Which.Id.Should().Be(visible.Id);
        seen[0].TotalVotes.Should().Be(1);
        seen[0].Results.Should().Contain(r => r.Votes == 1);

        // Un sondage visible d'un autre joueur reste invisible
        var attPoll = await admin.CreateAsync(new PollCreateRequest(
            fixture.AttPlayer.Id, "Titulaire ?", ["Oui", "Non"], null, VisibleToPlayer: true, IsAnonymous: false));
        await admin.CloseAsync(attPoll.Id);
        (await gkPlayer.GetVisibleForCurrentPlayerAsync())
            .Should().NotContain(p => p.Id == attPoll.Id);
    }

    // ===== Fixture base fichier : utilisateurs et joueurs minimaux =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _path;
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory Factory { get; }
        public FakeNotifications Notifications { get; } = new();
        public User Admin { get; private set; } = null!;
        public User GkCoach { get; private set; } = null!;
        public User GkPlayerUser { get; private set; } = null!;
        public Player GkPlayer { get; private set; } = null!;
        public Player AttPlayer { get; private set; } = null!;

        private Fixture(string path, DbContextOptions<VisionDbContext> options)
        {
            _path = path;
            _options = options;
            Factory = new TestDbFactory(options);
        }

        public static async Task<Fixture> CreateAsync()
        {
            var path = Path.Combine(Path.GetTempPath(), $"vision-polls-{Guid.NewGuid():N}.db");
            var options = new DbContextOptionsBuilder<VisionDbContext>()
                .UseSqlite($"Data Source={path}").Options;
            var fixture = new Fixture(path, options);
            await using var db = fixture.NewDb();
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");

            var admin = new User { Username = "admin", DisplayName = "Admin", Role = UserRole.Admin, PasswordHash = "x", IsActive = true };
            var gkCoach = new User { Username = "coach.gardiens", DisplayName = "Coach G", Role = UserRole.GoalkeeperCoach, PasswordHash = "x", IsActive = true };
            var gkPlayer = new Player
            {
                FirstName = "Jean", LastName = "Test", DateOfBirth = Today.AddYears(-20).AddDays(-30),
                Nationality = "Camerounaise", HeightCm = 190, WeightKg = 85, PreferredFoot = Foot.Right,
                PrimaryPosition = Position.Goalkeeper, Status = PlayerStatus.Tracked, CreatedAt = DateTime.UtcNow
            };
            var attPlayer = new Player
            {
                FirstName = "Paul", LastName = "Test", DateOfBirth = Today.AddYears(-21).AddDays(-30),
                Nationality = "Camerounaise", HeightCm = 178, WeightKg = 74, PreferredFoot = Foot.Right,
                PrimaryPosition = Position.Striker, Status = PlayerStatus.Tracked, CreatedAt = DateTime.UtcNow
            };
            var gkUser = new User
            {
                Username = "joueur.gk", DisplayName = "Jean Test", Role = UserRole.Player,
                PasswordHash = "x", IsActive = true, PlayerId = gkPlayer.Id
            };
            db.Users.AddRange(admin, gkCoach, gkUser);
            db.Players.AddRange(gkPlayer, attPlayer);

            db.MatchStats.Add(new MatchStat
            {
                PlayerId = gkPlayer.Id, Date = Today.AddDays(-2), Opponent = "Adv", Competition = "Championnat",
                MinutesPlayed = 90, Rating = 7.5
            });
            db.Evaluations.Add(new Evaluation
            {
                PlayerId = gkPlayer.Id, EvaluatorId = admin.Id, Date = Today.AddDays(-2), Context = EvaluationContext.Match
            });
            db.Evaluations.Add(new Evaluation
            {
                PlayerId = gkPlayer.Id, EvaluatorId = admin.Id, Date = Today.AddDays(-2), Context = EvaluationContext.Training
            });
            db.Evaluations.Add(new Evaluation
            {
                PlayerId = gkPlayer.Id, EvaluatorId = admin.Id, Date = Today.AddDays(-5), Context = EvaluationContext.Match
            });
            db.PlayerSnapshots.AddRange(
                Snapshot(gkPlayer.Id, Today.AddDays(-10), 68),
                Snapshot(gkPlayer.Id, Today.AddDays(-3), 70),
                Snapshot(gkPlayer.Id, Today.AddDays(-2), 72.4));
            await db.SaveChangesAsync();

            fixture.Admin = admin;
            fixture.GkCoach = gkCoach;
            fixture.GkPlayerUser = gkUser;
            fixture.GkPlayer = gkPlayer;
            fixture.AttPlayer = attPlayer;
            return fixture;
        }

        private static PlayerSnapshot Snapshot(Guid playerId, DateTime date, double ability) => new()
        {
            PlayerId = playerId, Date = date.Date, CurrentAbility = ability, Potential = 75,
            TalentScore = ability, Confidence = 0.8, InjuryRisk = 10
        };

        private VisionDbContext NewDb() => new(_options);

        public ActivityService ActivityService(User user) => new(Factory, new FakeCurrentUser(user));

        public PollService Polls(User user) => new(Factory, new FakeCurrentUser(user), Notifications);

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

    // Seules les demandes de creation sont enregistrees (visualisees dans les tests)
    private sealed class FakeNotifications : INotificationService
    {
        public List<NotificationCreateRequest> Requests { get; } = [];

        public Task<Notification?> CreateAsync(NotificationCreateRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult<Notification?>(null);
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
