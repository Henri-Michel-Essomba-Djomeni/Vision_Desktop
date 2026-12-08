using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vision.Application.Abstractions;
using Vision.Application.Benchmark;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Video;
using Vision.Desktop.Services;
using Vision.Desktop.ViewModels;
using Vision.Infrastructure;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Services;

namespace Vision.Desktop;

// System.Windows.Application est qualifie : le namespace Vision.Application existe
public partial class App : System.Windows.Application
{
    private IHost? _host;
    private int _handlingCrash;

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
        // Journalisation globale des plantages
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        try
        {
            base.OnStartup(e);

            _host = Host.CreateDefaultBuilder()
                .ConfigureServices(services =>
                {
                    services.AddInfrastructure();
                    services.AddSingleton<IScoringEngine, ScoringEngine>();
                    services.AddSingleton<IVideoStatsCalculator, VideoStatsCalculator>();
                    services.AddSingleton<IPeerBenchmarkService, PeerBenchmarkService>();
                    services.AddSingleton<IPermissionService, PermissionService>();

                    services.AddSingleton<INavigationService, NavigationService>();
                    services.AddSingleton<IDialogService, DialogService>();
                    services.AddSingleton<SessionService>();
                    services.AddSingleton<ISessionService>(sp => sp.GetRequiredService<SessionService>());
                    services.AddSingleton<ICurrentUserContext>(sp => sp.GetRequiredService<SessionService>());
                    services.AddSingleton<NotificationCenterViewModel>();
                    services.AddSingleton<IFileDialogService, FileDialogService>();
                    services.AddSingleton<IRadarImageService, RadarImageService>();
                    services.AddSingleton<ISpeechService, SpeechService>();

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
                    services.AddTransient<SendNotificationViewModel>();
                    services.AddTransient<ShortlistDialogViewModel>();
                    services.AddTransient<ShortlistPlayerDialogViewModel>();
                    services.AddTransient<PlayerShortlistDialogViewModel>();
                    services.AddTransient<AboutDialogViewModel>();
                    services.AddTransient<ChangePasswordDialogViewModel>();
                    services.AddTransient<PlayerCredentialsDialogViewModel>();
                    services.AddTransient<TelegramLinkDialogViewModel>();
                    services.AddTransient<UsersViewModel>();
                    services.AddTransient<MySpaceViewModel>();
                    services.AddTransient<ReportsViewModel>();
                    services.AddTransient<VideosViewModel>();
                    services.AddTransient<VideoPlayerViewModel>();
                    services.AddTransient<VideoImportDialogViewModel>();
                    services.AddTransient<AiPrivacyDialogViewModel>();
                    services.AddTransient<AssistantViewModel>();
                    services.AddTransient<PromotionDialogViewModel>();
                    services.AddTransient<PublicationsViewModel>();
                    services.AddTransient<PollsViewModel>();
                    services.AddTransient<TacticsViewModel>();
                    services.AddTransient<PublishLineupDialogViewModel>();
                    services.AddSingleton<PlayerCardRenderer>();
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
                // WAL + NORMAL : demarrage a froid nettement plus rapide sur disque lent
                await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
                await db.Database.ExecuteSqlRawAsync("PRAGMA synchronous=NORMAL;");
                await db.Database.MigrateAsync();
                await SeedData.EnsureSeedAsync(db);
                await SeedData.EnsureRolesAsync(db);
                await SeedData.EnsureLargeSquadAsync(db);
                var engine = _host.Services.GetRequiredService<IScoringEngine>();
                var scoringConfig = await _host.Services.GetRequiredService<ISettingsService>().GetConfigAsync();
                await SeedData.EnsureSnapshotHistoryAsync(db, engine, scoringConfig);
            }

            // Migration silencieuse : ancienne cle IA unique vers la cle Anthropic
            try
            {
                await AiKeyMigrator.MigrateAsync(_host.Services.GetRequiredService<ISecretStore>());
            }
            catch { /* le demarrage reste prioritaire */ }

            _host.Services.GetRequiredService<MainWindow>().Show();
        }
        catch (Exception ex)
        {
            // Un echec au demarrage ne doit jamais etre silencieux
            HandleCrash(ex, "Démarrage de l'application", blockUntilShown: true);
            Shutdown(1);
        }
    }

    // Fermeture de la fenetre : la lecture vocale s'arrete proprement
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleCrash(e.Exception, "Exception non gérée (interface)");
        e.Handled = true;
    }

    private void OnAppDomainUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception
            ?? new InvalidOperationException(e.ExceptionObject?.ToString() ?? "Exception inconnue");
        HandleCrash(exception, "Exception non gérée (AppDomain)", blockUntilShown: true);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        HandleCrash(e.Exception, "Exception de tâche non observée");
        e.SetObserved();
    }

    // Ecrit le journal puis affiche le dialogue sombre avec acces au fichier
    private void HandleCrash(Exception exception, string context, bool blockUntilShown = false)
    {
        var path = CrashLogService.TryWrite(exception, context);

        // Evite une boucle si le dialogue de plantage leve lui-meme une exception
        if (Interlocked.Exchange(ref _handlingCrash, 1) != 0) return;

        try
        {
            var message = $"Une erreur inattendue s'est produite.\n\n{exception.Message}\n\n" +
                          (path is null
                              ? "Le journal de plantage n'a pas pu être écrit."
                              : $"Le journal a été enregistré :\n{path}");

            void Show()
            {
                try
                {
                    var dialogs = _host?.Services.GetService<IDialogService>();
                    if (dialogs != null)
                    {
                        dialogs.ShowCrash(message, path);
                        return;
                    }
                }
                catch
                {
                    // On tente le dialogue statique en secours
                }

                try { DialogService.ShowCrashDialog("Erreur inattendue", message, path); }
                catch { /* l'affichage ne doit pas masquer le plantage d'origine */ }
            }

            if (Dispatcher.CheckAccess()) Show();
            else if (!Dispatcher.HasShutdownStarted)
            {
                if (blockUntilShown) Dispatcher.Invoke(Show);
                else Dispatcher.BeginInvoke(Show);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _handlingCrash, 0);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        // Arret de la lecture vocale avant la fermeture de l'hote
        try { _host?.Services.GetService<ISpeechService>()?.Stop(); }
        catch { /* fermeture en cours : rien a signaler */ }
        if (_host is not null) { await _host.StopAsync(); _host.Dispose(); }
        base.OnExit(e);
    }
}
