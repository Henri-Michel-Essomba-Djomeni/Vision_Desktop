using Vision.Application.Models;
using Vision.Domain.Enums;

namespace Vision.Application.Video;

// Contexte anonyme envoye au modele : poste, age et marqueurs seulement.
// Aucun nom de joueur, aucun club, aucune donnee identifiante.
public sealed record AiClipContext(
    string PositionLabel,
    int AgeYears,
    IReadOnlyList<VideoMarkerInfo> Markers);

// Construction pure des prompts de l'analyse video (systeme + utilisateur)
public static class VideoAnalysisPromptBuilder
{
    public const string SystemPrompt =
        "Tu es un analyste vidéo football expérimenté. Analyse uniquement les images fournies, " +
        "extraites dans l'ordre chronologique d'une séquence de match. " +
        "Décris uniquement ce qui est visible, indique ton niveau de certitude, " +
        "n'invente aucune statistique et ne cherche pas à identifier de personne. " +
        "Réponds uniquement avec un objet JSON strict, sans texte autour, au format : " +
        "{\"summary\":\"...\",\"dribbling\":{\"observations\":[\"...\"],\"score\":0,\"confidence\":0}," +
        "\"passing\":{\"observations\":[\"...\"],\"score\":0,\"confidence\":0}," +
        "\"positioning\":{\"observations\":[\"...\"],\"score\":0,\"confidence\":0}," +
        "\"defending\":{\"observations\":[\"...\"],\"score\":0,\"confidence\":0}," +
        "\"strengths\":[\"...\"],\"improvements\":[\"...\"]," +
        "\"keyMoments\":[{\"timeSec\":0,\"description\":\"...\"}],\"caveats\":[\"...\"]} " +
        "Les scores sont des appréciations de 0 à 100, la confiance va de 0 à 1.";

    public static (string SystemPrompt, string UserText) Build(AiClipContext context)
    {
        var markers = context.Markers.Count == 0
            ? "Aucun marqueur posé par le staff."
            : string.Join("\n", context.Markers.Select(m =>
                $"- à {Math.Round(m.TimeSec)} s : {MarkerLabel(m.Type)}"));

        var userText =
            $"Contexte anonymisé : poste du joueur {context.PositionLabel}, âge {context.AgeYears} ans.\n" +
            $"Marqueurs posés par le staff sur cette séquence :\n{markers}\n" +
            "Analyse les images jointes et réponds avec le JSON strict demandé, en français.";
        return (SystemPrompt, userText);
    }

    public static string MarkerLabel(VideoMarkerType type) => type switch
    {
        VideoMarkerType.Dribble => "Dribble",
        VideoMarkerType.Pass => "Passe",
        VideoMarkerType.Shot => "Tir",
        VideoMarkerType.Defense => "Action défensive",
        VideoMarkerType.Goal => "But",
        VideoMarkerType.Mistake => "Erreur",
        _ => "Note"
    };
}
