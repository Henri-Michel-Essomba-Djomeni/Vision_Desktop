using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

// Lecture et ecriture des reglages par utilisateur (une ligne par couple utilisateur/cle)
public sealed class AppSettingService : IAppSettingService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;

    public AppSettingService(IDbContextFactory<VisionDbContext> factory) => _factory = factory;

    public async Task<string?> GetAsync(Guid userId, string key, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        return await db.AppSettings.AsNoTracking()
            .Where(s => s.UserId == userId && s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task SetAsync(Guid userId, string key, string value, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var setting = await db.AppSettings
            .FirstOrDefaultAsync(s => s.UserId == userId && s.Key == key, cancellationToken);
        if (setting == null)
            db.AppSettings.Add(new AppSetting { UserId = userId, Key = key, Value = value });
        else
            setting.Value = value;
        await db.SaveChangesAsync(cancellationToken);
    }
}
