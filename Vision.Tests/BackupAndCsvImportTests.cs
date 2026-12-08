using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Services;
using Xunit;

namespace Vision.Tests;

// Sauvegarde puis restauration identiques, fichier corrompu refuse,
// reinitialisation conserve admin et parametres mais supprime les joueurs,
// non-Admin refuse (base temporaire)
public sealed class BackupAndCsvImportTests
{
    [Fact]
    public async Task Backup_ThenRestore_RestoresIdenticalState()
    {
        await using var fixture = await Fixture.CreateAsync();
        var backupPath = fixture.TempPath("sauvegarde", ".visionbackup");

        await fixture.Backup(fixture.Admin).CreateBackupAsync(backupPath);
        File.Exists(backupPath).Should().BeTrue();

        // Mutation apres la sauvegarde
        await using (var db = fixture.NewDb())
        {
            db.Players.Add(Fixture.NewPlayer("Nouveau", "Ajouté"));
            var original = await db.Players.FirstAsync(p => p.LastName == "Persistant");
            db.Players.Remove(original);
            await db.SaveChangesAsync();
        }

        await fixture.Backup(fixture.Admin).RestoreBackupAsync(backupPath);

        await using var check = fixture.NewDb();
        var names = await check.Players.Select(p => p.LastName).ToListAsync();
        names.Should().BeEquivalentTo(["Dupont", "Persistant"]);
    }

    [Fact]
    public async Task Restore_CorruptFileRefused_DatabaseUnchanged()
    {
        await using var fixture = await Fixture.CreateAsync();
        var corrupt = fixture.TempPath("corrompu", ".visionbackup");
        await File.WriteAllTextAsync(corrupt, "ceci n'est pas une base SQLite");

        var act = async () => await fixture.Backup(fixture.Admin).RestoreBackupAsync(corrupt);
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*corrompu*");

        await using var check = fixture.NewDb();
        (await check.Players.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Reset_KeepsAdminAccountsAndScoringSettings_DeletesPlayers()
    {
        await using var fixture = await Fixture.CreateAsync();

        await fixture.Backup(fixture.Admin).ResetDataAsync();

        await using var db = fixture.NewDb();
        (await db.Players.CountAsync()).Should().Be(0);
        (await db.Users.AnyAsync(u => u.Username == "admin" && u.Role == UserRole.Admin)).Should().BeTrue();
        (await db.Users.AnyAsync(u => u.Role == UserRole.Player)).Should().BeFalse(
            "les comptes joueurs sont supprimes avec les joueurs");
        (await db.ScoringSettings.AnyAsync(s => s.Key == "Test.Config" && s.Value == 42)).Should().BeTrue(
            "les parametres de scoring sont conserves");
    }

    [Fact]
    public async Task NonAdmin_RefusedEverywhere()
    {
        await using var fixture = await Fixture.CreateAsync();
        var path = fixture.TempPath("refuse", ".visionbackup");

        var create = async () => await fixture.Backup(fixture.HeadCoach).CreateBackupAsync(path);
        await create.Should().ThrowAsync<UnauthorizedAccessException>();

        var reset = async () => await fixture.Backup(fixture.HeadCoach).ResetDataAsync();
        await reset.Should().ThrowAsync<UnauthorizedAccessException>();

        var restore = async () => await fixture.Backup(fixture.HeadCoach).RestoreBackupAsync(path);
        await restore.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task CsvImport_PreviewImportDuplicatesInvalidAndUtf8Accents()
    {
        await using var fixture = await Fixture.CreateAsync();
        var csv = fixture.TempPath("joueurs", ".csv");
        await File.WriteAllTextAsync(csv,
            "Prénom,Nom,Date de naissance,Nationalité,Taille (cm),Poids (kg),Pied,Poste,Club\n"
            + "Élise,Éclaircie,12/03/2007,Camerounaise,172,64,Gauche,Ailier,Académie Horizon\n"
            + "Jean,Dupont,01/01/2006,Camerounaise,180,75,Droit,Milieu central,Académie Horizon\n"
            + "Bad,Date,32/13/2006,Camerounaise,180,75,Droit,Milieu central,Académie Horizon\n"
            + "Taille,Mauvaise,01/01/2006,Camerounaise,120,75,Droit,Milieu central,Académie Horizon\n"
            + "Clubfake,Inconnu,01/01/2006,Camerounaise,180,75,Droit,Milieu central,Club Inexistant\n"
            + "Élise,Éclaircie,12/03/2007,Camerounaise,172,64,Gauche,Ailier,Académie Horizon\n",
            new System.Text.UTF8Encoding(false));

        var service = fixture.Csv(fixture.Admin);
        var preview = await service.PreviewAsync(csv);
        preview.ValidCount.Should().Be(1);
        preview.DuplicateCount.Should().Be(2, "Jean existe deja et Élise est repetee dans le fichier");
        preview.InvalidCount.Should().Be(3);
        preview.Rows.Single(r => r.DisplayName.Contains("Date")).Reason.Should().Contain("Date de naissance");
        preview.Rows.Single(r => r.DisplayName.Contains("Mauvaise")).Reason.Should().Contain("Taille");
        preview.Rows.Single(r => r.DisplayName.Contains("Inconnu")).Reason.Should().Contain("Club introuvable");

        var summary = await service.ImportAsync(csv);
        summary.ImportedCount.Should().Be(1);

        await using var db = fixture.NewDb();
        (await db.Players.AnyAsync(p => p.FirstName == "Élise" && p.LastName == "Éclaircie"))
            .Should().BeTrue("les accents UTF-8 sont preserves");
        (await db.Players.CountAsync(p => p.LastName == "Dupont")).Should().Be(1);
    }

    [Fact]
    public async Task CsvImport_PlayerRoleRefused_AndTemplateHasHeaders()
    {
        await using var fixture = await Fixture.CreateAsync();

        var act = async () => await fixture.Csv(fixture.PlayerUser).PreviewAsync("x.csv");
        await act.Should().ThrowAsync<UnauthorizedAccessException>();

        var template = fixture.Csv(fixture.Admin).BuildTemplateCsv();
        template.Should().Contain("Prénom").And.Contain("Date de naissance").And.Contain("Poste");
    }

    // ===== Fixture base fichier temporaire =====

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _path;
        private readonly DbContextOptions<VisionDbContext> _options;
        public TestDbFactory Factory { get; }
        public User Admin { get; private set; } = null!;
        public User HeadCoach { get; private set; } = null!;
        public User PlayerUser { get; private set; } = null!;

        private Fixture(string path, DbContextOptions<VisionDbContext> options)
        {
            _path = path;
            _options = options;
            Factory = new TestDbFactory(options);
        }

        public static Player NewPlayer(string first, string last) => new()
        {
            FirstName = first, LastName = last,
            DateOfBirth = new DateTime(2006, 1, 1),
            Nationality = "Camerounaise", HeightCm = 180, WeightKg = 75,
            PreferredFoot = Foot.Right, PrimaryPosition = Position.CentralMid,
            Status = PlayerStatus.Tracked, CreatedAt = DateTime.UtcNow
        };

        public static async Task<Fixture> CreateAsync()
        {
            var path = Path.Combine(Path.GetTempPath(), $"vision-backup-{Guid.NewGuid():N}.db");
            var options = new DbContextOptionsBuilder<VisionDbContext>()
                .UseSqlite($"Data Source={path}").Options;
            var fixture = new Fixture(path, options);
            await using var db = fixture.NewDb();
            // Base migree comme en production (historique EF present pour les sauvegardes)
            await db.Database.MigrateAsync();

            var admin = new User { Username = "admin", DisplayName = "Admin", Role = UserRole.Admin, PasswordHash = "x", IsActive = true };
            var headCoach = new User { Username = "coach", DisplayName = "Coach", Role = UserRole.HeadCoach, PasswordHash = "x", IsActive = true };
            var club = new Club { Name = "Académie Horizon", Country = "Cameroun", City = "Yaoundé", Level = ClubLevel.Academy };
            var existing = NewPlayer("Jean", "Dupont");
            var second = NewPlayer("Alice", "Persistant");
            fixture.PlayerUser = new User
            {
                Username = "joueur.test", DisplayName = "Jean Dupont", Role = UserRole.Player,
                PasswordHash = "x", IsActive = true, PlayerId = existing.Id
            };
            db.Users.AddRange(admin, headCoach, fixture.PlayerUser);
            db.Clubs.Add(club);
            db.Players.AddRange(existing, second);
            db.ScoringSettings.Add(new ScoringSetting { Key = "Test.Config", Value = 42 });
            await db.SaveChangesAsync();

            fixture.Admin = admin;
            fixture.HeadCoach = headCoach;
            return fixture;
        }

        public VisionDbContext NewDb() => new(_options);

        public string TempPath(string name, string extension) =>
            Path.Combine(Path.GetTempPath(), $"vision-{name}-{Guid.NewGuid():N}{extension}");

        public DataBackupService Backup(User user) => new(Factory, new FakeCurrentUser(user), null, _path);

        public PlayerCsvImportService Csv(User user) => new(Factory, new FakeCurrentUser(user));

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
}
