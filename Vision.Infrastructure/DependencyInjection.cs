using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;
using Vision.Infrastructure.Services;
using Vision.Infrastructure.Services.Channels;

namespace Vision.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Factory : un contexte par operation, adapte a une application de bureau
        services.AddDbContextFactory<VisionDbContext>(o =>
            o.UseSqlite($"Data Source={DatabasePath.Get()}"));
        services.AddSingleton<IPermissionService, PermissionService>();
        services.AddSingleton<IAuditLogService, AuditLogService>();
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IAppSettingService, AppSettingService>();
        services.AddSingleton<IDashboardService, DashboardService>();
        services.AddSingleton<IPlayerService, PlayerService>();
        services.AddSingleton<IEvaluationService, EvaluationService>();
        services.AddSingleton<IMatchStatService, MatchStatService>();
        services.AddSingleton<ITalentDetectionService, TalentDetectionService>();
        services.AddSingleton<IShortlistService, ShortlistService>();
        services.AddSingleton<IComparisonService, ComparisonService>();
        services.AddSingleton<ICareerService, CareerService>();
        services.AddSingleton<IInjuryService, InjuryService>();
        services.AddSingleton<IReportService, ReportService>();

        // Secrets locaux et canal Telegram
        services.AddSingleton<ISecretStore>(_ => new DpapiSecretStore());
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(10) });
        services.AddSingleton<ITelegramBotClient, TelegramBotClient>();
        services.AddSingleton<INotificationChannel, InAppChannel>();
        services.AddSingleton<INotificationChannel, TelegramChannel>();
        services.AddSingleton<ITelegramLinkService, TelegramLinkService>();

        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<INotificationGenerator, NotificationGenerator>();

        // Module video (ffmpeg resolu au premier usage)
        services.AddSingleton<IFfmpegService, FfmpegService>();
        services.AddSingleton<IVideoService, VideoService>();

        // Analyse IA des videos (deux fournisseurs + factory de choix/bascule)
        services.AddSingleton<AnthropicClient>();
        services.AddSingleton<GeminiClient>();
        services.AddSingleton<IAiClientFactory, AiClientFactory>();
        services.AddSingleton<DemoAiClient>();
        services.AddSingleton<IVideoAnalysisService, VideoAnalysisService>();
        services.AddSingleton<IPromotionService, PromotionService>();
        services.AddSingleton<IYouTubeAuthService, YouTubeAuthService>();
        services.AddSingleton<IYouTubeUploadService, YouTubeUploadService>();
        services.AddSingleton<ISnapshotService, SnapshotService>();
        services.AddSingleton<IBenchmarkService, BenchmarkService>();
        services.AddSingleton<IActivityService, ActivityService>();
        services.AddSingleton<IPollService, PollService>();
        services.AddSingleton<ILineupService, LineupService>();
        services.AddSingleton<ITacticsService, TacticsService>();
        services.AddSingleton<ITacticsExportService, TacticsExportService>();
        services.AddSingleton<IDataBackupService, DataBackupService>();
        services.AddSingleton<IPlayerCsvImportService, PlayerCsvImportService>();
        services.AddSingleton<IAssistantService, AssistantService>();
        return services;
    }
}
