using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Domain.Entities;
using Vision.Infrastructure.Data;

namespace Vision.Infrastructure.Services;

public class SettingsService : ISettingsService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    public SettingsService(IDbContextFactory<VisionDbContext> factory) => _factory = factory;

    public async Task<ScoringConfig> GetConfigAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var config = DefaultScoringConfig.Create();

        var weights = await db.ScoringWeights.AsNoTracking().ToListAsync();
        if (weights.Count > 0)
            config.Weights = weights.GroupBy(w => w.Position)
                .ToDictionary(g => g.Key, g => g.ToDictionary(w => w.Attribute, w => w.Weight));

        var settings = await db.ScoringSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
        config.ApplySettings(settings);
        return config;
    }

    public async Task SaveConfigAsync(ScoringConfig config)
    {
        await using var db = await _factory.CreateDbContextAsync();
        await db.ScoringWeights.ExecuteDeleteAsync();
        await db.ScoringSettings.ExecuteDeleteAsync();
        foreach (var (pos, weights) in config.Weights)
            foreach (var (attr, weight) in weights)
                db.ScoringWeights.Add(new ScoringWeight { Position = pos, Attribute = attr, Weight = weight });
        foreach (var (key, value) in config.ToSettings())
            db.ScoringSettings.Add(new ScoringSetting { Key = key, Value = value });
        await db.SaveChangesAsync();
    }

    public Task ResetToDefaultAsync() => SaveConfigAsync(DefaultScoringConfig.Create());
}
