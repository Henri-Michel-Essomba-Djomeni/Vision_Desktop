using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Infrastructure.Security;

// Centralise les regles d'acces appliquees dans les services
internal static class AccessGuard
{
    public static void EnsureAuthenticated(ICurrentUserContext user)
    {
        if (!user.IsAuthenticated)
            throw new UnauthorizedAccessException("Utilisateur non authentifié.");
    }

    public static void EnsurePermission(ICurrentUserContext user, Permission permission)
    {
        EnsureAuthenticated(user);
        if (!user.Can(permission))
            throw new UnauthorizedAccessException("Action non autorisée pour ce rôle.");
    }

    public static bool CanViewPlayer(ICurrentUserContext user, Player player)
    {
        if (!user.IsAuthenticated) return false;
        if (user.Role == UserRole.Player)
            return user.PlayerId.HasValue && user.PlayerId.Value == player.Id;

        var allowed = user.AllowedPositions();
        return allowed.Contains(player.PrimaryPosition);
    }

    public static bool CanViewPlayer(ICurrentUserContext user, Guid playerId, Position primaryPosition)
    {
        if (!user.IsAuthenticated) return false;
        if (user.Role == UserRole.Player)
            return user.PlayerId.HasValue && user.PlayerId.Value == playerId;
        return user.AllowedPositions().Contains(primaryPosition);
    }

    public static void EnsureCanViewPlayer(ICurrentUserContext user, Player player)
    {
        EnsureAuthenticated(user);
        if (!CanViewPlayer(user, player))
            throw new UnauthorizedAccessException("Accès refusé à ce joueur.");
    }

    public static void EnsureCanViewPlayer(ICurrentUserContext user, Guid playerId, Position primaryPosition)
    {
        EnsureAuthenticated(user);
        if (!CanViewPlayer(user, playerId, primaryPosition))
            throw new UnauthorizedAccessException("Accès refusé à ce joueur.");
    }

    public static IQueryable<Player> FilterPlayers(IQueryable<Player> query, ICurrentUserContext user)
    {
        if (!user.IsAuthenticated) return query.Where(_ => false);
        if (user.Role == UserRole.Player)
            return user.PlayerId.HasValue
                ? query.Where(p => p.Id == user.PlayerId.Value)
                : query.Where(_ => false);

        var allowed = user.AllowedPositions().ToArray();
        return allowed.Length == Enum.GetValues<Position>().Length
            ? query
            : query.Where(p => allowed.Contains(p.PrimaryPosition));
    }

    public static IEnumerable<T> FilterPlayers<T>(IEnumerable<T> items, ICurrentUserContext user, Func<T, Player> selector)
    {
        if (!user.IsAuthenticated) return Enumerable.Empty<T>();
        if (user.Role == UserRole.Player)
            return user.PlayerId.HasValue ? items.Where(i => selector(i).Id == user.PlayerId.Value) : Enumerable.Empty<T>();
        var allowed = user.AllowedPositions();
        return allowed.Count == Enum.GetValues<Position>().Length
            ? items
            : items.Where(i => allowed.Contains(selector(i).PrimaryPosition));
    }

    public static bool CanViewContracts(ICurrentUserContext user) =>
        user.IsAuthenticated && user.Can(Permission.ViewContractsFinance);

    public static bool CanViewContractAmounts(ICurrentUserContext user) =>
        CanViewContracts(user) && user.Role != UserRole.Doctor && user.Role != UserRole.HeadCoach;

    public static void RedactContractAmounts(Contract contract, ICurrentUserContext user)
    {
        if (CanViewContractAmounts(user)) return;
        contract.AnnualSalary = null;
        contract.ReleaseClause = null;
    }

    public static void RedactContractAmounts(IEnumerable<Contract> contracts, ICurrentUserContext user)
    {
        if (CanViewContractAmounts(user)) return;
        foreach (var c in contracts)
        {
            c.AnnualSalary = null;
            c.ReleaseClause = null;
        }
    }
}
