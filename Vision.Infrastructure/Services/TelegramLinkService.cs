using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Notifications;
using Vision.Application.Security;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Codes de liaison en memoire (10 min) et enregistrement du TelegramChatId sur l'utilisateur
public sealed class TelegramLinkService : ITelegramLinkService
{
    private sealed class LinkState
    {
        public Guid UserId { get; init; }
        public DateTime ExpiresAt { get; init; }
        public long LastUpdateId;
    }

    private readonly ITelegramBotClient _client;
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IAuditLogService _audit;
    private readonly Func<DateTime> _clock;
    private readonly ConcurrentDictionary<string, LinkState> _codes = new(StringComparer.Ordinal);

    public TelegramLinkService(ITelegramBotClient client, IDbContextFactory<VisionDbContext> factory,
        ICurrentUserContext user, IAuditLogService audit, Func<DateTime>? clock = null)
    {
        _client = client;
        _factory = factory;
        _user = user;
        _audit = audit;
        _clock = clock ?? (() => DateTime.Now);
    }

    public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) =>
        _client.IsConfiguredAsync(cancellationToken);

    public async Task<string?> GetBotUsernameAsync(CancellationToken cancellationToken = default)
    {
        if (!await _client.IsConfiguredAsync(cancellationToken)) return null;
        try { return (await _client.GetMeAsync(cancellationToken)).Username; }
        catch (Exception ex) when (ex is TelegramApiException or HttpRequestException)
        {
            // Le dialogue affichera un nom generique si getMe echoue
            return null;
        }
    }

    public async Task<TelegramLinkCode> CreateCodeAsync(Guid userId,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage(userId);
        if (!await _client.IsConfiguredAsync(cancellationToken))
            throw new InvalidOperationException(
                "Aucun jeton Telegram n'est configuré. Un administrateur doit le renseigner dans Paramètres > Intégrations.");

        var now = _clock();

        // Un seul code actif par utilisateur ; les codes expires sont purges
        foreach (var pair in _codes)
        {
            if (pair.Value.ExpiresAt <= now || pair.Value.UserId == userId)
                _codes.TryRemove(pair.Key, out _);
        }

        string code;
        do { code = TelegramLinkCodes.Generate(); } while (_codes.ContainsKey(code));

        var username = await GetBotUsernameAsync(cancellationToken) ?? "";
        var expiresAt = now.Add(TelegramLinkCodes.Lifetime);
        _codes[code] = new LinkState { UserId = userId, ExpiresAt = expiresAt };
        return new TelegramLinkCode(code, username, expiresAt);
    }

    public async Task<TelegramLinkStatus> PollAsync(Guid userId, string code,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage(userId);
        if (!await _client.IsConfiguredAsync(cancellationToken))
            return new TelegramLinkStatus(TelegramLinkState.NotConfigured,
                "Aucun jeton Telegram n'est configuré.");

        if (!_codes.TryGetValue(code, out var state) || state.UserId != userId)
            return new TelegramLinkStatus(TelegramLinkState.InvalidCode,
                "Ce code de liaison n'est plus valide. Relancez la liaison.");

        if (TelegramLinkCodes.IsExpired(state.ExpiresAt, _clock()))
        {
            _codes.TryRemove(code, out _);
            return new TelegramLinkStatus(TelegramLinkState.Expired,
                "Le code a expiré. Relancez la liaison pour obtenir un nouveau code.");
        }

        IReadOnlyList<TelegramUpdate> updates;
        try
        {
            var offset = Interlocked.Read(ref state.LastUpdateId) + 1;
            updates = await _client.GetUpdatesAsync(offset, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (TelegramApiException ex)
        {
            // Reseau indisponible : on continue a interroger sans bloquer le dialogue
            return TelegramLinkStatus.Waiting(TelegramRedaction.Redact(ex.Message));
        }
        catch (HttpRequestException ex)
        {
            return TelegramLinkStatus.Waiting(TelegramRedaction.Redact(ex.Message));
        }

        foreach (var update in updates)
        {
            if (update.UpdateId > Interlocked.Read(ref state.LastUpdateId))
                Interlocked.Exchange(ref state.LastUpdateId, update.UpdateId);

            if (string.IsNullOrWhiteSpace(update.ChatId)) continue;
            if (!TelegramLinkCodes.Matches(update.Text, code)) continue;

            var chatId = update.ChatId;
            await using var db = await _factory.CreateDbContextAsync(cancellationToken);
            var target = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
            if (target == null)
                return new TelegramLinkStatus(TelegramLinkState.InvalidCode, "Utilisateur introuvable.");

            // Un compte Telegram ne peut etre lie qu'a un seul utilisateur
            var others = await db.Users
                .Where(u => u.TelegramChatId == chatId && u.Id != userId)
                .ToListAsync(cancellationToken);
            foreach (var other in others) other.TelegramChatId = null;

            target.TelegramChatId = chatId;
            await db.SaveChangesAsync(cancellationToken);
            _codes.TryRemove(code, out _);

            // Accuse de reception dans Telegram : au mieux, sans annuler la liaison
            try { await _client.SendMessageAsync(chatId, "Compte lié", cancellationToken); }
            catch { /* le message de confirmation n'est pas critique */ }

            await _audit.LogAsync(_user.UserId, "LinkTelegram", "User", userId.ToString());
            return new TelegramLinkStatus(TelegramLinkState.Linked, "Compte lié avec succès.");
        }

        return TelegramLinkStatus.Waiting();
    }

    public async Task UnlinkAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        EnsureCanManage(userId);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var target = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                     ?? throw new InvalidOperationException("Utilisateur introuvable.");

        target.TelegramChatId = null;
        await db.SaveChangesAsync(cancellationToken);

        foreach (var pair in _codes)
            if (pair.Value.UserId == userId) _codes.TryRemove(pair.Key, out _);

        await _audit.LogAsync(_user.UserId, "UnlinkTelegram", "User", userId.ToString());
    }

    public async Task<bool> IsLinkedAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        EnsureCanManage(userId);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        return await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.TelegramChatId != null && u.TelegramChatId != "")
            .FirstOrDefaultAsync(cancellationToken);
    }

    // Un utilisateur lie son propre compte ; un admin peut lier n'importe quel compte
    private void EnsureCanManage(Guid targetUserId)
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (targetUserId != _user.UserId && !_user.Can(Permission.ManageUsers))
            throw new UnauthorizedAccessException("Accès refusé à ce compte Telegram.");
    }
}
