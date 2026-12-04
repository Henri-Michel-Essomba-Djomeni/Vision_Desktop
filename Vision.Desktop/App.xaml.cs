using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Desktop.Services;
using Vision.Desktop.ViewModels;
using Vision.Infrastructure;
using Vision.Infrastructure.Data;

namespace Vision.Desktop;

// System.Windows.Application est qualifie : le namespace Vision.Application existe
public partial class App : System.Windows.Application
{
    private IHost? _host;

    // Culture fr-FR avant la creation du premier FrameworkElement
    static App()
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        CultureInfo.DefaultThreadCurrentCulture = fr;
        CultureInfo.DefaultThreadCurrentUICulture = fr;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("fr-FR")));
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                services.AddInfrastructure();
                services.AddSingleton<IScoringEngine, ScoringEngine>();
                services.AddSingleton<IPermissionService, PermissionService>();

                services.AddSingleton<INavigationService, NavigationService>();
                services.AddSingleton<IDialogService, DialogService>();
                services.AddSingleton<SessionService>();
                services.AddSingleton<ISessionService>(sp => sp.GetRequiredService<SessionService>());
                services.AddSingleton<ICurrentUserContext>(sp => sp.GetRequiredService<SessionService>());
                services.AddSingleton<IAlertService, AlertService>();
                services.AddSingleton<IFileDialogService, FileDialogService>();
                services.AddSingleton<IRadarImageService, RadarImageService>();

                services.AddSingleton<MainViewModel>();
                services.AddTransient<LoginViewModel>();
                services.AddTransient<DashboardViewModel>();
                services.AddTransient<PlayersViewModel>();
                services.AddTransient<PlayerProfileViewModel>();
                services.AddTransient<PlayerEditViewModel>();
                services.AddTransient<EvaluationViewModel>();
                services.AddTransient<MatchEntryViewModel>();
                services.AddTransient<MatchesViewModel>();
                services.AddTransient<TalentDetectionViewModel>();
                services.AddTransient<ComparisonViewModel>();
                services.AddTransient<CareerViewModel>();
                services.AddTransient<CareerEntryDialogViewModel>();
                services.AddTransient<ContractDialogViewModel>();
                services.AddTransient<GoalDialogViewModel>();
                services.AddTransient<MedicalViewModel>();
                services.AddTransient<InjuryDialogViewModel>();
                services.AddTransient<ShortlistsViewModel>();
                services.AddTransient<ShortlistDialogViewModel>();
                services.AddTransient<ShortlistPlayerDialogViewModel>();
                services.AddTransient<PlayerShortlistDialogViewModel>();
                services.AddTransient<AboutDialogViewModel>();
                services.AddTransient<ChangePasswordDialogViewModel>();
                services.AddTransient<UsersViewModel>();
                services.AddTransient<MySpaceViewModel>();
                services.AddTransient<ReportsViewModel>();
                services.AddTransient<SettingsViewModel>();
                services.AddTransient<PlaceholderViewModel>();
                services.AddSingleton<MainWindow>();
            })
            .Build();
        await _host.StartAsync();

        // Creation / mise a jour de la base, puis donnees de demonstration
        var factory = _host.Services.GetRequiredService<IDbContextFactory<VisionDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            await db.Database.MigrateAsync();
            await SeedData.EnsureSeedAsync(db);
            await SeedData.EnsureRolesAsync(db);
        }

        _host.Services.GetRequiredService<MainWindow>().Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null) { await _host.StopAsync(); _host.Dispose(); }
        base.OnExit(e);
    }
}
