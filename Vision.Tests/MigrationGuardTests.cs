using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vision.Infrastructure.Data;

namespace Vision.Tests;

// Garde-fou : le modele EF et les migrations doivent rester synchronises,
// et le vrai chemin de demarrage (migrations + seed) doit fonctionner sur une base vide
public sealed class MigrationGuardTests : IDisposable
{
    private readonly string _databasePath;
    private readonly DbContextOptions<VisionDbContext> _options;

    public MigrationGuardTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"vision-migrations-{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<VisionDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options;
    }

    [Fact]
    public void Model_has_no_pending_changes()
    {
        using var db = new VisionDbContext(_options);

        var hasPendingChanges = db.Database.HasPendingModelChanges();

        hasPendingChanges.Should().BeFalse(
            "Le modèle a changé : lance dotnet ef migrations add ... " +
            "(--project Vision.Infrastructure --startup-project Vision.Desktop --output-dir Data/Migrations) " +
            "puis relance l'application.");
    }

    [Fact]
    public async Task All_migrations_apply_and_seed_runs_on_empty_database()
    {
        await using var db = new VisionDbContext(_options);

        // Chemin reel de demarrage : toutes les migrations sur une base vide
        await db.Database.MigrateAsync();

        var applied = await db.Database.GetAppliedMigrationsAsync();
        applied.Should().NotBeEmpty("les migrations doivent s'appliquer sur une base vide");

        // Puis le seed et les comptes, sans erreur
        await SeedData.EnsureSeedAsync(db);
        await SeedData.EnsureRolesAsync(db);

        (await db.Users.AnyAsync()).Should().BeTrue();
        (await db.Players.AnyAsync()).Should().BeTrue();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_databasePath)) File.Delete(_databasePath);
        }
        catch
        {
            // Un fichier temporaire restant ne doit pas faire echouer les tests
        }
    }
}
