using Vision.Application.Models;
using Vision.Domain.Enums;

namespace Vision.Application.Abstractions;

public record UserListItem(Guid Id, string Username, string DisplayName, UserRole Role, Guid? PlayerId,
    string? PlayerName, bool IsActive, DateTime? LastLoginAt, bool IsTelegramLinked = false);

public record CreateUserRequest(string Username, string DisplayName, string Password, UserRole Role, Guid? PlayerId, string? Email, string? Phone);

public interface IUserService
{
    Task<IReadOnlyList<UserListItem>> GetAllAsync();
    Task<Guid> CreateAsync(CreateUserRequest request);
    Task ChangeRoleAsync(Guid userId, UserRole newRole);
    Task SetActiveAsync(Guid userId, bool isActive);
    Task LinkPlayerAsync(Guid userId, Guid? playerId);
    Task ResetPasswordAsync(Guid userId, string newPassword);

    // Crée un compte Player pour chaque joueur qui n'en a pas encore (idempotent)
    Task<PlayerAccountCreationResult> CreateMissingPlayerAccountsAsync();
}
