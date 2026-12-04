namespace Vision.Application.Abstractions;

public interface IAuditLogService
{
    Task LogAsync(Guid userId, string action, string entityType, string? entityId = null);
}
