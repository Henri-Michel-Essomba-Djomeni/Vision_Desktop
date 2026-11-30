using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    public AuthService(IDbContextFactory<VisionDbContext> factory) => _factory = factory;

    public async Task<User?> LoginAsync(string username, string password)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var name = username.Trim().ToLower();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == name);
        return user != null && Verify(password, user.PasswordHash) ? user : null;
    }

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);

    public bool Verify(string password, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch { return false; }
    }

    public async Task ChangePasswordAsync(Guid userId, string oldPassword, string newPassword)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new InvalidOperationException("Utilisateur introuvable.");
        if (!Verify(oldPassword, user.PasswordHash))
            throw new InvalidOperationException("L'ancien mot de passe est incorrect.");
        user.PasswordHash = Hash(newPassword);
        await db.SaveChangesAsync();
    }
}
