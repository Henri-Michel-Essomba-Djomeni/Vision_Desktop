using Vision.Application.Models;
using Vision.Application.Scoring;

namespace Vision.Application.Video;

// Donnees joueur pretes pour l'assistant : aucun nom, club, naissance ni montant.
// Le medical n'est inclus que si le role courant y est autorise (voir service).
public sealed record AssistantPlayerData(
    string PositionLabel,
    int AgeYears,
    double CurrentAbility,
    double Potential,
    double? Performance,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses,
    double Minutes7Days,
    double Minutes28Days,
    string? InjuryStatus,
    double? InjuryRisk);

// Construction pure du contexte envoye au modele (testee sans base ni reseau)
public static class AssistantContextBuilder
{
    public static string BuildPlayer(AssistantPlayerData player, bool includeMedical)
    {
        var lines = new List<string>
        {
            $"Poste : {player.PositionLabel}",
            $"Âge : {player.AgeYears} ans",
            $"Niveau actuel : {ScoreText(player.CurrentAbility)} sur 100",
            $"Potentiel : {ScoreText(player.Potential)} sur 100",
            player.Performance.HasValue
                ? $"Performance récente : {ScoreText(player.Performance.Value)} sur 100"
                : "Performance récente : non disponible (aucun match)",
            $"Charge récente : {Number(player.Minutes7Days)} minutes sur 7 jours, {Number(player.Minutes28Days)} minutes sur 28 jours"
        };

        if (player.Strengths.Count > 0)
            lines.Add("Points forts : " + string.Join(", ", player.Strengths));
        if (player.Weaknesses.Count > 0)
            lines.Add("Points faibles : " + string.Join(", ", player.Weaknesses));

        if (includeMedical)
        {
            lines.Add($"État de blessure : {player.InjuryStatus ?? "Aucune blessure active"}");
            if (player.InjuryRisk.HasValue)
                lines.Add($"Risque de blessure : {Number(player.InjuryRisk.Value)} sur 100");
        }

        return string.Join("\n", lines);
    }

    // Synthese d'effectif : agregats uniquement, jamais de ligne par joueur nomme
    public static string BuildSquad(IReadOnlyList<AssistantPlayerData> players, int activeInjuries)
    {
        if (players.Count == 0) return "Effectif : aucun joueur dans le périmètre du rôle.";

        var average = players.Average(p => p.CurrentAbility);
        var potential = players.Average(p => p.Potential);
        var performances = players.Where(p => p.Performance.HasValue).Select(p => p.Performance!.Value).ToList();
        var perfText = performances.Count == 0
            ? "non disponible"
            : $"{ScoreText(performances.Average())} sur 100";
        var byPosition = players.GroupBy(p => p.PositionLabel)
            .OrderBy(g => g.Key, StringComparer.CurrentCulture)
            .Select(g => $"{g.Key} : {g.Count()}");

        return string.Join("\n",
        [
            $"Effectif suivi : {players.Count} joueurs",
            $"Répartition par poste : {string.Join(", ", byPosition)}",
            $"Niveau moyen : {ScoreText(average)} sur 100",
            $"Potentiel moyen : {ScoreText(potential)} sur 100",
            $"Performance moyenne : {perfText}",
            $"Blessures actives : {activeInjuries}"
        ]);
    }

    private static string ScoreText(double value) =>
        Math.Round(value).ToString("0", Labels.Culture);

    private static string Number(double value) =>
        Math.Round(value).ToString("0", Labels.Culture);
}
