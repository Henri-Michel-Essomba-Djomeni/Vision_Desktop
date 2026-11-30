using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vision.Infrastructure;
using Vision.Infrastructure.Data;

namespace Vision.Desktop;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddInfrastructure())
            .Build();
        await _host.StartAsync();

        // Creation / mise a jour de la base au demarrage
        var factory = _host.Services.GetRequiredService<IDbContextFactory<VisionDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            await db.Database.MigrateAsync();
            // Phase 1b : await SeedData.EnsureSeedAsync(db);
        }

        new MainWindow().Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null) { await _host.StopAsync(); _host.Dispose(); }
        base.OnExit(e);
    }
}
