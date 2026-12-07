namespace Vision.Application.Models;

// Vue d'un instantane quotidien (aucune donnee identifiante)
public sealed record PlayerSnapshotInfo(
    DateTime Date,
    double CurrentAbility,
    double Potential,
    double? Performance,
    double TalentScore,
    double Confidence,
    double InjuryRisk);
