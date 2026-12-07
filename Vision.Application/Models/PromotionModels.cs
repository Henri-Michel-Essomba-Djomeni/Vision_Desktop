using Vision.Domain.Enums;

namespace Vision.Application.Models;

// Donnees publiables d'un joueur : aucun champ sensible ne peut y entrer
// (ni adresse, ni telephone, ni sante, ni contrat, ni date de naissance exacte).
public sealed record PromotionPlayerData(
    string FirstName,
    string LastName,
    string PositionLabel,
    int AgeYears,
    string ClubName,
    IReadOnlyList<(string Label, int Value)> TopStrengths,
    string StyleLabel);

// Clip candidat a la promotion, avec sa proposition automatique
public sealed record PromotionClipCandidate(
    Guid ClipId,
    string Title,
    string? ThumbnailPath,
    double DurationSec,
    DateTime RecordedAt,
    bool IsBestMoment,
    int PositiveMarkers,
    bool Suggested);

// Demande de generation (pack ou vitrine)
public sealed record PromotionGenerateRequest(
    Guid PlayerId,
    IReadOnlyList<Guid> ClipIds,
    string Caption,
    SocialPlatform Platform,
    bool PublicationAuthorized,
    byte[]? PlayerCardPng = null,
    string PrivacyStatus = "private");

// Resultat d'une generation : la publication enregistree et son dossier
public sealed record PromotionResult(SocialPostInfo Post, string OutputPath);

// Vue d'une publication pour l'ecran Publications
public sealed record SocialPostInfo(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    SocialPlatform Platform,
    string Caption,
    SocialPostStatus Status,
    string? ExternalUrl,
    string? OutputPath,
    DateTime CreatedAt);
