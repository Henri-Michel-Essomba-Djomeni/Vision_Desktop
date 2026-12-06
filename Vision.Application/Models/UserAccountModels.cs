namespace Vision.Application.Models;

// Identifiants générés pour un compte joueur (mot de passe temporaire affiché une seule fois)
public sealed record PlayerAccountCredential(
    Guid PlayerId,
    string PlayerName,
    string Username,
    string TemporaryPassword);

// Résultat de la création en masse des comptes joueurs
public sealed record PlayerAccountCreationResult(
    int CreatedCount,
    int SkippedCount,
    IReadOnlyList<PlayerAccountCredential> Accounts);
