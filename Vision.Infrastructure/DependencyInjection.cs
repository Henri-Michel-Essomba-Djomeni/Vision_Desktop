using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Services;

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
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<INotificationGenerator, NotificationGenerator>();
        return services;
    }
}
