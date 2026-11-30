using Vision.Domain.Entities;
namespace Vision.Application.Abstractions;

public interface IShortlistService
{
    Task<IReadOnlyList<Shortlist>> GetAllAsync();
    Task<Shortlist> CreateAsync(string name);
    Task RenameAsync(Guid id, string name);
    Task AddPlayerAsync(Guid shortlistId, Guid playerId, string? reason);
    Task RemovePlayerAsync(Guid shortlistId, Guid playerId);
}
