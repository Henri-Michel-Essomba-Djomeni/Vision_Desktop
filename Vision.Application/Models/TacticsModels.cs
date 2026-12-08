using Vision.Application.Tactics;
using Vision.Domain.Enums;

namespace Vision.Application.Models;

// Poste d'une composition vu par l'interface (joueur et disponibilite inclus)
public sealed record LineupSlotInfo(
    int SlotIndex,
    Position Position,
    Guid? PlayerId,
    string? PlayerName,
    double X,
    double Y,
    bool IsStarter,
    bool IsCaptain,
    string? Instruction,
    AvailabilityStatus? Availability);

// Composition complete avec ses postes
public sealed record LineupInfo(
    Guid Id,
    string Name,
    FormationCode Formation,
    string? Opponent,
    DateTime? MatchDate,
    string? Notes,
    LineupStatus Status,
    string CreatedByName,
    DateTime CreatedAt,
    DateTime? PublishedAt,
    IReadOnlyList<LineupSlotInfo> Slots);

// Creation d'une composition (statut Draft ou Proposal selon le role)
public sealed record LineupCreateRequest(
    string Name,
    FormationCode Formation,
    string? Opponent,
    DateTime? MatchDate,
    string? Notes);

// Mise a jour d'un poste : joueur, capitaine et consigne
public sealed record LineupSlotUpdate(
    int SlotIndex,
    Guid? PlayerId,
    bool IsCaptain,
    string? Instruction);

// Note strategique visible
public sealed record StrategyInfo(
    Guid Id,
    string Title,
    string Content,
    DateTime? MatchDate,
    Guid? LineupId,
    StrategyVisibility Visibility,
    string CreatedByName,
    DateTime CreatedAt,
    DateTime? PublishedAt);

public sealed record StrategyCreateRequest(
    string Title,
    string Content,
    DateTime? MatchDate,
    Guid? LineupId,
    StrategyVisibility Visibility,
    bool Publish);

// Seance d'entrainement affichee
public sealed record TrainingSessionInfo(
    Guid Id,
    DateTime Date,
    TrainingType Type,
    string Title,
    string Details,
    string CoachName,
    IReadOnlyList<Position> TargetPositions);

public sealed record TrainingSessionCreateRequest(
    DateTime Date,
    TrainingType Type,
    string Title,
    string Details,
    IReadOnlyList<Position> TargetPositions);

// Joueur du panneau tactique : score, poste et disponibilite dans la portee du role
public sealed record LineupPlayerInfo(
    Guid Id,
    string FullName,
    Position Position,
    Position? SecondaryPosition,
    double TalentScore,
    AvailabilityStatus Availability,
    string AvailabilityReason);

// Apercu de publication : combien de joueurs seront notifies
public sealed record LineupPublishPreview(
    string LineupName,
    int AssignedCount,
    int WithAccountCount,
    int WithoutAccountCount);
