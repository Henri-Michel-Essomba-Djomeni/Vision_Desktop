using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Factory : un contexte par operation, adapte a une application de bureau
        services.AddDbContextFactory<VisionDbContext>(o =>
            o.UseSqlite($"Data Source={DatabasePath.Get()}"));
        return services;
    }
}
