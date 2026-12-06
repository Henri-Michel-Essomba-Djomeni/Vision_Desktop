namespace Vision.Application.Abstractions;

// Reglages propres a chaque utilisateur, persistes en base (table AppSettings)
public interface IAppSettingService
{
    Task<string?> GetAsync(Guid userId, string key, CancellationToken cancellationToken = default);
    Task SetAsync(Guid userId, string key, string value, CancellationToken cancellationToken = default);
}
