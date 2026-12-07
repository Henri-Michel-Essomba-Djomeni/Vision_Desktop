namespace Vision.Application.Promotion;

// Verifications bloquantes avant toute promotion : consentement enregistre,
// note obligatoire pour un mineur, autorisation explicite de publier.
public static class PromotionGuard
{
    public sealed record Input(
        bool HasClip,
        bool ConsentConfirmed,
        bool IsMinor,
        string? ConsentNote,
        bool PublicationAuthorized);

    public static void Ensure(Input input)
    {
        if (!input.HasClip)
            throw new InvalidOperationException(
                "Sélectionnez au moins un clip à promouvoir.");
        if (!input.ConsentConfirmed)
            throw new InvalidOperationException(
                "Le consentement du joueur n'est pas enregistré pour ce clip : promotion refusée.");
        if (input.IsMinor && string.IsNullOrWhiteSpace(input.ConsentNote))
            throw new InvalidOperationException(
                "Joueur mineur : la note de consentement est obligatoire (qui a consenti : le joueur ou le tuteur légal).");
        if (!input.PublicationAuthorized)
            throw new InvalidOperationException(
                "Cochez la case « J'ai l'autorisation de publier cette vidéo et ces informations » pour générer la promotion.");
    }
}
