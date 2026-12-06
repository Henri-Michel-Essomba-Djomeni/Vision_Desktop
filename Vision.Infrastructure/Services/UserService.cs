using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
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
                u.IsActive, u.LastLoginAt,
                u.TelegramChatId != null && u.TelegramChatId != ""))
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

    // Cree un compte Player par joueur sans compte ; n'ecrase jamais un compte existant
    public async Task<PlayerAccountCreationResult> CreateMissingPlayerAccountsAsync()
    {
        AccessGuard.EnsurePermission(_user, Permission.ManageUsers);
        await using var db = await _factory.CreateDbContextAsync();

        var players = await db.Players.AsNoTracking()
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
            .ToListAsync();

        var linkedPlayerIds = await db.Users.AsNoTracking()
            .Where(u => u.PlayerId != null)
            .Select(u => u.PlayerId!.Value)
            .ToListAsync();
        var linked = linkedPlayerIds.ToHashSet();

        var usernames = (await db.Users.AsNoTracking().Select(u => u.Username).ToListAsync())
            .Select(u => u.ToLowerInvariant())
            .ToHashSet();

        var accounts = new List<PlayerAccountCredential>();
        foreach (var player in players)
        {
            if (linked.Contains(player.Id)) continue;

            var username = BuildUsername(player, usernames);
            var temporaryPassword = GenerateTemporaryPassword();
            db.Users.Add(new User
            {
                Username = username,
                DisplayName = player.FullName,
                PasswordHash = _auth.Hash(temporaryPassword),
                Role = UserRole.Player,
                PlayerId = player.Id,
                IsActive = true,
                MustChangePassword = true
            });

            accounts.Add(new PlayerAccountCredential(player.Id, player.FullName, username, temporaryPassword));
        }

        if (accounts.Count > 0) await db.SaveChangesAsync();

        // Journalisation de l'operation (une seule entree pour le lot)
        await _audit.LogAsync(_user.UserId, "CreatePlayerAccounts", "User", accounts.Count.ToString());

        var skipped = players.Count - accounts.Count;
        return new PlayerAccountCreationResult(accounts.Count, skipped, accounts);
    }

    // Identifiant stable : joueur.prenom.nom.n (n incremente en cas de collision)
    private static string BuildUsername(Player player, HashSet<string> taken)
    {
        var baseName = $"joueur.{Slug(player.FirstName)}.{Slug(player.LastName)}";
        var suffix = 1;
        string candidate;
        do
        {
            candidate = $"{baseName}.{suffix++}";
        } while (taken.Contains(candidate));

        taken.Add(candidate);
        return candidate;
    }

    // Minuscules sans accents ni caracteres speciaux
    private static string Slug(string value)
    {
        var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) builder.Append(c);
        }
        var slug = builder.ToString();
        return string.IsNullOrEmpty(slug) ? "x" : slug;
    }

    // Mot de passe temporaire aleatoire de 10 caracteres (sans caracteres ambigus)
    private static string GenerateTemporaryPassword(int length = 10)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        var bytes = RandomNumberGenerator.GetBytes(length);
        var chars = new char[length];
        for (var i = 0; i < length; i++) chars[i] = alphabet[bytes[i] % alphabet.Length];
        return new string(chars);
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new InvalidOperationException("Le mot de passe doit contenir au moins 8 caractères.");
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
