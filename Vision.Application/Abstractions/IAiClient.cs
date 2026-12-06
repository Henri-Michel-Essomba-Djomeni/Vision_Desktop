using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Client du modele IA multimodale : envoie images + texte, retourne le texte brut.
// Aucune erreur ne contient la cle d'API.
public interface IAiClient
{
    Task<string> SendAsync(AiRequest request, CancellationToken cancellationToken = default);

    // Petite requete texte seul pour valider la configuration (Parametres)
    Task<string> TestAsync(string model, CancellationToken cancellationToken = default);
}
