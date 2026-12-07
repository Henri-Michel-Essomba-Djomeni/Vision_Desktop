using Vision.Application.Abstractions;
using Vision.Application.Models;

namespace Vision.Infrastructure.Services;

// Client de demonstration : reponse fictive mais valide, sans aucun appel reseau.
// Utilise uniquement si le mode demonstration est active dans les reglages.
public sealed class DemoAiClient : IAiClient
{
    public const string DemoJson = """
        {
          "summary": "DÉMONSTRATION : contenu fictif, non issu de la vidéo. Ceci est un exemple de rapport d'analyse IA généré sans modèle réel, pour découvrir l'interface.",
          "dribbling": { "observations": ["Démonstration : le joueur semble à l'aise balle au pied sur les images fictives."], "score": 72, "confidence": 0.4 },
          "passing": { "observations": ["Démonstration : passes plutôt orientées vers l'avant."], "score": 68, "confidence": 0.4 },
          "positioning": { "observations": ["Démonstration : remplacement correct entre les lignes."], "score": 65, "confidence": 0.35 },
          "defending": { "observations": ["Démonstration : pressing discret sur les images proposées."], "score": 60, "confidence": 0.35 },
          "strengths": ["Démonstration : volume de jeu intéressant."],
          "improvements": ["Démonstration : qualité des contrôles orientés à travailler."],
          "keyMoments": [{ "timeSec": 12, "description": "Démonstration : action fictive à cet instant." }],
          "caveats": ["Contenu fictif généré sans analyse réelle de la vidéo.", "Ne jamais utiliser en évaluation."]
        }
        """;

    public Task<string> SendAsync(AiRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(DemoJson);
    }

    // Conseil fictif pour l'assistant par role (mode demonstration uniquement)
    public const string DemoAdviceJson = """
        {
          "title": "DÉMONSTRATION : contenu fictif",
          "summary": "DÉMONSTRATION : contenu fictif, non issu des données du club. Ceci est un exemple de conseil généré sans modèle réel, pour découvrir l'interface.",
          "recommendations": [
            { "title": "Exemple de priorité haute", "detail": "Démonstration : point de vigilance fictif à titre d'illustration.", "priority": "haute" },
            { "title": "Exemple de priorité moyenne", "detail": "Démonstration : axe de travail fictif.", "priority": "moyenne" }
          ],
          "cautions": ["Contenu fictif généré sans analyse réelle.", "Ne jamais appliquer tel quel sans validation du staff."]
        }
        """;

    public Task<string> SendAdviceAsync(AiRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(DemoAdviceJson);
    }

    public Task<string> TestAsync(string model, CancellationToken cancellationToken = default) =>
        Task.FromResult("OK");
}
