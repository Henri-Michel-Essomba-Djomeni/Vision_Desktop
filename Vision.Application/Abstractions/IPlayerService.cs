using Vision.Application.Models;
using Vision.Domain.Entities;
namespace Vision.Application.Abstractions;

public interface IPlayerService
{
    Task<IReadOnlyList<PlayerListItem>> GetListAsync(PlayerFilter filter);
    Task<Player?> GetByIdAsync(Guid id);
    Task<PlayerProfileData?> GetProfileAsync(Guid id);
    Task<Player> CreateAsync(Player player);
    Task UpdateAsync(Player player);
    Task ArchiveAsync(Guid id);
    Task<PlayerScoringInput> BuildScoringInputAsync(Guid playerId, DateTime asOf);
    Task<IReadOnlyList<Club>> GetClubsAsync();
}
