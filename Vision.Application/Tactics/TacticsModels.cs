using Vision.Domain.Enums;

namespace Vision.Application.Tactics;

// Statut de disponibilite d'un joueur pour une composition
public enum AvailabilityStatus { Available, Reserve, Unavailable }

// Charge medicale et physique d'un joueur sur les derniers jours
public sealed record PlayerAvailabilityInput(
    bool HasActiveInjury,
    double InjuryRisk,
    int MinutesLast7Days);

// Resultat du calcul de disponibilite, avec la raison en francais
public sealed record AvailabilityResult(AvailabilityStatus Status, string Reason);

// Joueur candidat a la proposition automatique (score et disponibilite connus)
public sealed record SuggestPlayerInput(
    Guid Id,
    Position Position,
    Position? SecondaryPosition,
    double TalentScore,
    AvailabilityStatus Availability,
    IReadOnlyDictionary<AttributeKey, double> Attributes);

// Poste propose par l'algorithme, avec sa justification en francais
public sealed record SuggestedSlot(
    int SlotIndex,
    Position Position,
    double X,
    double Y,
    Guid? PlayerId,
    double? EffectiveScore,
    string Justification);

// Proposition complete : titulaires, remplacants et capitaine
public sealed record LineupSuggestion(
    FormationCode Formation,
    IReadOnlyList<SuggestedSlot> Starters,
    IReadOnlyList<SuggestedSlot> Bench,
    Guid? CaptainPlayerId,
    string CaptainJustification);

// Affectation fournie au validateur (titulaires uniquement)
public sealed record SlotAssignment(
    int SlotIndex,
    Position Position,
    Guid? PlayerId,
    bool IsCaptain);

// Resultat de validation : erreurs bloquantes et avertissements separes
public sealed record LineupValidation(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

// Score d'un joueur aligne, pour la comparaison de deux compositions
public sealed record LineupSlotScore(Position Position, double TalentScore);

// Moyennes par ligne (defense, milieu, attaque) et globale
public sealed record LineupLineScores(double Defense, double Midfield, double Attack, double Overall);

public sealed record LineupComparison(LineupLineScores First, LineupLineScores Second);
