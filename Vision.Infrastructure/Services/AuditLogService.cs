using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public sealed class AuditLogService : IAuditLogService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;

    public AuditLogService(IDbContextFactory<VisionDbContext> factory)
    {
        _factory = factory;
    }

    public async Task LogAsync(Guid userId, string action, string entityType, string? entityId = null)
    {
        await using var db = await _factory.CreateDbContextAsync();
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            At = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }
}
