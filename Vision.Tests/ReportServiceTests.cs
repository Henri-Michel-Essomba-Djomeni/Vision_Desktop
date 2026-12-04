using System.Text;
using FluentAssertions;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

public class ReportServiceTests
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public async Task ExportPdfGenereUnFichierValide()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vision-test-{Guid.NewGuid():N}.pdf");
        try
        {
            var service = CreateService();
            await service.ExportPlayerPdfAsync(Guid.NewGuid(), path, OnePixelPng, "Testeur");

            File.Exists(path).Should().BeTrue();
            new FileInfo(path).Length.Should().BeGreaterThan(1000);
            File.ReadAllBytes(path).Take(4).Should().Equal("%PDF"u8.ToArray());
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task ExportCsvEcritEnteteEtLignes()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vision-test-{Guid.NewGuid():N}.csv");
        try
        {
            var service = CreateService();
            var rows = new[]
            {
                new PlayerListItem(Guid.NewGuid(), "Lina Moreau", 19, Position.Winger, "Lyon", Foot.Right,
                    82.4, PlayerProfile.Gem, PlayerStatus.Tracked),
                new PlayerListItem(Guid.NewGuid(), "Adam \"Le\" Muller", 24, Position.Striker, "Nice; Sud", Foot.Left,
                    71.2, PlayerProfile.ReliableStarter, PlayerStatus.InSquad)
            };

            await service.ExportPlayersCsvAsync(rows, path);

            var bytes = await File.ReadAllBytesAsync(path);
            bytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF); // BOM UTF-8 pour Excel
            var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            text.Should().StartWith("Nom;Age;Poste;Club;Pied;Score de talent;Profil;Statut");
            text.Should().Contain("Lina Moreau;19;Ailier;Lyon;Droit;82.4;Pépite");
            text.Should().Contain("\"Adam \"\"Le\"\" Muller\""); // guillemets CSV doublés
            text.Should().Contain("\"Nice; Sud\"");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static PlayerProfileData SampleProfile() => new()
    {
        Player = new Player
        {
            FirstName = "Lina",
            LastName = "Moreau",
            DateOfBirth = new DateTime(2007, 5, 12),
            Nationality = "France",
            HeightCm = 172,
            WeightKg = 64,
            PreferredFoot = Foot.Right,
            PrimaryPosition = Position.Winger,
            MatchStats = new List<MatchStat>
            {
                new() { Date = new DateTime(2026, 10, 1), MinutesPlayed = 90, Goals = 1, Assists = 1 }
            }
        },
        ClubName = "Lyon",
        ContractEnd = new DateTime(2028, 6, 30),
        Attributes = new Dictionary<AttributeKey, double>(),
        Score = new ScoreResult
        {
            CurrentAbility = 74.2,
            Potential = 86.5,
            Performance = 71.8,
            TalentScore = 79.6,
            Confidence = 0.82,
            InjuryRisk = 18,
            RiskLevel = RiskLevel.Low,
            Profile = PlayerProfile.Gem,
            Archetype = "Ailière percutante",
            Recommendation = Recommendation.FollowClosely,
            Justification = new List<JustificationItem>
            {
                new(JustificationKind.Positive, "Potentiel élevé"),
                new(JustificationKind.Info, "Données complètes")
            }
        }
    };

    private static ReportService CreateService() =>
        new(new FakePlayers(SampleProfile()), new FakeCurrentUser(), new NoopAuditLogService());

    private sealed class FakeCurrentUser : ICurrentUserContext
    {
        private readonly PermissionService _permissions = new();
        public User? CurrentUser { get; private set; } = new()
        {
            Id = Guid.NewGuid(), Username = "admin", DisplayName = "Admin", Role = UserRole.Admin
        };
        public bool IsAuthenticated => CurrentUser != null;
        public Guid UserId => CurrentUser?.Id ?? Guid.Empty;
        public UserRole Role => CurrentUser?.Role ?? UserRole.Admin;
        public Guid? PlayerId => CurrentUser?.PlayerId;
        public bool Can(Permission permission) => CurrentUser != null && _permissions.Can(CurrentUser.Role, permission);
        public IReadOnlySet<Position> AllowedPositions() =>
            CurrentUser != null ? _permissions.AllowedPositions(CurrentUser.Role) : new HashSet<Position>();
        public event EventHandler? Changed;
        public void SetUser(User? user) { CurrentUser = user; Changed?.Invoke(this, EventArgs.Empty); }
    }

    private sealed class NoopAuditLogService : IAuditLogService
    {
        public Task LogAsync(Guid userId, string action, string entityType, string? entityId = null) => Task.CompletedTask;
    }

    private sealed class FakePlayers : IPlayerService
    {
        private readonly PlayerProfileData _profile;
        public FakePlayers(PlayerProfileData profile) => _profile = profile;

        public Task<IReadOnlyList<PlayerListItem>> GetListAsync(PlayerFilter filter) =>
            Task.FromResult<IReadOnlyList<PlayerListItem>>(Array.Empty<PlayerListItem>());
        public Task<Player?> GetByIdAsync(Guid id) => Task.FromResult<Player?>(_profile.Player);
        public Task<PlayerProfileData?> GetProfileAsync(Guid id) => Task.FromResult<PlayerProfileData?>(_profile);
        public Task<Player> CreateAsync(Player player) => Task.FromResult(player);
        public Task UpdateAsync(Player player) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id) => Task.CompletedTask;
        public Task<PlayerScoringInput> BuildScoringInputAsync(Guid playerId, DateTime asOf) =>
            Task.FromResult(new PlayerScoringInput { AsOf = asOf });
        public Task<IReadOnlyList<Club>> GetClubsAsync() =>
            Task.FromResult<IReadOnlyList<Club>>(Array.Empty<Club>());
    }
}
