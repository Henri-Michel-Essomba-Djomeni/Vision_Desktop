using Vision.Domain.Entities;
namespace Vision.Application.Abstractions;

public interface IAuthService
{
    Task<User?> LoginAsync(string username, string password);
    string Hash(string password);
    bool Verify(string password, string hash);
    Task ChangePasswordAsync(Guid userId, string oldPassword, string newPassword);
}
