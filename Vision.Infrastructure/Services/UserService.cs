using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

public class UserService : IUserService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IAuditLogService _audit;
    private readonly IAuthService _auth;

    public UserService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IAuditLogService audit, IAuthService auth)
    {
        _factory = factory;
        _user = user;
        _audit = audit;
        _auth = auth;
    }

    public async Task<IReadOnlyList<UserListItem>> GetAllAsync()
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking()
            .Include(u => u.Player)
            .OrderBy(u => u.Username)
            .Select(u => new UserListItem(u.Id, u.Username, u.DisplayName, u.Role, u.PlayerId,
                u.Player != null ? u.Player.FirstName + " " + u.Player.LastName : null,
                u.IsActive, u.LastLoginAt))
            .ToListAsync();
    }

    public async Task<Guid> CreateAsync(CreateUserRequest request)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);
        ValidatePassword(request.Password);
        await using var db = await _factory.CreateDbContextAsync();

        var username = request.Username.Trim();
        if (await db.Users.AnyAsync(u => u.Username == username))
            throw new InvalidOperationException("Cet identifiant existe déjà.");

        if (request.Role == UserRole.Player && request.PlayerId == null)
            throw new InvalidOperationException("Un compte Joueur doit être lié à un joueur.");

        if (request.PlayerId != null)
        {
            var exists = await db.Players.AnyAsync(p => p.Id == request.PlayerId.Value);
            if (!exists) throw new InvalidOperationException("Joueur lié introuvable.");
        }

        var entity = new User
        {
            Username = username,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = _auth.Hash(request.Password),
            Role = request.Role,
            PlayerId = request.Role == UserRole.Player ? request.PlayerId : null,
            Email = NullIfEmpty(request.Email),
            Phone = NullIfEmpty(request.Phone),
            IsActive = true,
            MustChangePassword = true
        };

        db.Users.Add(entity);
        await db.SaveChangesAsync();
        return entity.Id;
    }

    public async Task ChangeRoleAsync(Guid userId, UserRole newRole)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);
        await using var db = await _factory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new InvalidOperationException("Utilisateur introuvable.");

        var oldRole = user.Role;
        user.Role = newRole;
        if (newRole != UserRole.Player)
            user.PlayerId = null;

        await db.SaveChangesAsync();
        await _audit.LogAsync(_user.UserId, "ChangeRole", "User", $"{userId}:{oldRole}->{newRole}");
    }

    public async Task SetActiveAsync(Guid userId, bool isActive)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);
        await using var db = await _factory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new InvalidOperationException("Utilisateur introuvable.");
        if (user.Id == _user.UserId && !isActive)
            throw new InvalidOperationException("Vous ne pouvez pas désactiver votre propre compte.");
        user.IsActive = isActive;
        await db.SaveChangesAsync();
    }

    public async Task LinkPlayerAsync(Guid userId, Guid? playerId)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);
        await using var db = await _factory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new InvalidOperationException("Utilisateur introuvable.");
        if (user.Role != UserRole.Player)
            throw new InvalidOperationException("Seul un compte Joueur peut être lié à un joueur.");
        if (playerId != null && !await db.Players.AnyAsync(p => p.Id == playerId.Value))
            throw new InvalidOperationException("Joueur lié introuvable.");
        user.PlayerId = playerId;
        await db.SaveChangesAsync();
    }

    public async Task ResetPasswordAsync(Guid userId, string newPassword)
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);
        ValidatePassword(newPassword);
        await using var db = await _factory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new InvalidOperationException("Utilisateur introuvable.");
        user.PasswordHash = _auth.Hash(newPassword);
        user.MustChangePassword = true;
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        await db.SaveChangesAsync();
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new InvalidOperationException("Le mot de passe doit contenir au moins 8 caractères.");
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
