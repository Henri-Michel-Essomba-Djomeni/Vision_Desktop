using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Activite quotidienne : matchs + evaluations + variation de niveau du jour,
// calculee depuis les instantanes (aucun nouveau calcul de scoring)
public sealed class ActivityService : IActivityService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;

    public ActivityService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user)
    {
        _factory = factory;
        _user = user;
    }

    public async Task<ActivityRangeInfo> GetRangeAsync(Guid playerId, DateTime from, DateTime to,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        from = from.Date;
        to = to.Date;
        if (to < from)
            throw new ArgumentException("La date de fin doit être après la date de début.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await db.Players.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == playerId, cancellationToken)
            ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);

        var matchCounts = await CountByDayAsync(
            db.MatchStats.AsNoTracking().Where(m => m.PlayerId == playerId && m.Date >= from && m.Date <= to)
                .Select(m => m.Date), cancellationToken);
        var evalCounts = await CountByDayAsync(
            db.Evaluations.AsNoTracking().Where(e => e.PlayerId == playerId && e.Date >= from && e.Date <= to)
                .Select(e => e.Date), cancellationToken);

        // Instantanes jusqu'a la fin de periode : le dernier avant le debut sert de reference
        var snapshots = await db.PlayerSnapshots.AsNoTracking()
            .Where(s => s.PlayerId == playerId && s.Date <= to)
            .OrderBy(s => s.Date)
            .Select(s => new { Day = s.Date, s.CurrentAbility })
            .ToListAsync(cancellationToken);
        var byDay = snapshots
            .GroupBy(s => s.Day.Date)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.Day).First().CurrentAbility);

        double? previous = snapshots
            .Where(s => s.Day.Date < from)
            .OrderByDescending(s => s.Day)
            .Select(s => (double?)s.CurrentAbility)
            .FirstOrDefault();

        var days = new List<ActivityDayInfo>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            var matches = matchCounts.GetValueOrDefault(day);
            var evaluations = evalCounts.GetValueOrDefault(day);
            double delta = 0;
            if (byDay.TryGetValue(day, out var ability))
            {
                if (previous.HasValue) delta = ability - previous.Value;
                previous = ability;
            }

            var intensity = matches + evaluations + (Math.Abs(delta) >= 0.05 ? 1 : 0);
            days.Add(new ActivityDayInfo(day, matches, evaluations, delta, intensity));
        }

        return new ActivityRangeInfo(playerId, from, to, days);
    }

    private static async Task<Dictionary<DateTime, int>> CountByDayAsync(
        IQueryable<DateTime> dates, CancellationToken cancellationToken)
    {
        var list = await dates.ToListAsync(cancellationToken);
        return list.GroupBy(d => d.Date).ToDictionary(g => g.Key, g => g.Count());
    }
}
