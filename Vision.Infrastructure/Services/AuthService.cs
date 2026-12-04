using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public class AuthService : IAuthService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly IAuditLogService _audit;

    public AuthService(IDbContextFactory<VisionDbContext> factory, IAuditLogService audit)
    {
        _factory = factory;
        _audit = audit;
    }

    public async Task<User?> LoginAsync(string username, string password)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var name = username.Trim().ToLower();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == name);
        if (user == null) return null;

        if (!user.IsActive)
            throw new InvalidOperationException("Ce compte est désactivé.");

        if (user.LockedUntil.HasValue && user.LockedUntil.Value > DateTime.UtcNow)
        {
            var remaining = Math.Ceiling((user.LockedUntil.Value - DateTime.UtcNow).TotalMinutes);
            throw new InvalidOperationException($"Compte verrouillé. Réessayez dans {remaining:0} min.");
        }

        if (!Verify(password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockedUntil = DateTime.UtcNow.Add(LockoutDuration);
                user.FailedLoginCount = 0;
            }
            await db.SaveChangesAsync();
            return null;
        }

        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        user.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await _audit.LogAsync(user.Id, "Login", "User", user.Id.ToString());
        return user;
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
        user.MustChangePassword = false;
        await db.SaveChangesAsync();
    }
}
