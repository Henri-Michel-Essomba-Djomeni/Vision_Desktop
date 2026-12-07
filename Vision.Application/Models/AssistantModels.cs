using Vision.Domain.Enums;

namespace Vision.Application.Models;

// Demande de conseil : joueur optionnel (null = effectif), modele de demande, question libre
public sealed record AssistantRequest(Guid? PlayerId, string TemplateKey, string Question);

// Recommandation unique du conseil, priorite normalisee haute|moyenne|basse
public sealed record AssistantRecommendation(string Title, string Detail, string Priority);

// Conseil structure retourne par l'IA ou le mode demonstration
public sealed record AssistantAdvice(
    string Title,
    string Summary,
    IReadOnlyList<AssistantRecommendation> Recommendations,
    IReadOnlyList<string> Cautions);

// Session d'historique : seuls les champs de suivi, jamais de donnees identifiantes
public sealed record AssistantSessionInfo(
    Guid Id,
    Guid UserId,
    Guid? PlayerId,
    UserRole Role,
    string TemplateKey,
    string Prompt,
    string ResultJson,
    string Provider,
    string Model,
    bool IsDemo,
    DateTime CreatedAt,
    AssistantAdvice? Advice);

// Reponse IA inexploitable pour l'assistant
public sealed class AssistantParseException : Exception
{
    public AssistantParseException(string message) : base(message) { }
}
