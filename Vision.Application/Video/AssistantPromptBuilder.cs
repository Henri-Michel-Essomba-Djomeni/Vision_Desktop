using Vision.Domain.Enums;

namespace Vision.Application.Video;

// Prompts systeme par role + consigne utilisateur (modele de demande + question libre).
// Le contexte fourni par le service est deja anonyme et limite aux droits du role.
public static class AssistantPromptBuilder
{
    private const string JsonContract =
        "Réponds uniquement avec un objet JSON strict, sans texte autour, au format : " +
        "{\"title\":\"...\",\"summary\":\"...\",\"recommendations\":[{\"title\":\"...\",\"detail\":\"...\",\"priority\":\"moyenne\"}],\"cautions\":[\"...\"]} " +
        "Chaque priorité vaut haute, moyenne ou basse. N'invente aucune donnée absente du contexte fourni.";

    public static string SystemPromptFor(UserRole role) => role switch
    {
        UserRole.FitnessCoach =>
            "Tu es l'assistant du préparateur physique d'un club de football. À partir du contexte fourni, " +
            "propose un travail physique adapté et des recommandations de récupération (charge, sommeil, retours de blessure). " +
            "Reste prudent : ne prescris jamais de reprise après blessure sans validation du médecin. " + JsonContract,
        UserRole.Doctor =>
            "Tu es l'assistant du médecin du club. Produis une synthèse de risque et des points de vigilance " +
            "à partir du contexte fourni. C'est une aide à la décision et non un avis médical : " +
            "toute décision reste au médecin traitant. " + JsonContract,
        UserRole.GoalkeeperCoach =>
            "Tu es l'assistant de l'entraîneur des gardiens de but. Propose des axes d'amélioration du secteur " +
            "gardien de but et des exercices concrets adaptés au contexte fourni. " + JsonContract,
        UserRole.DefenderCoach =>
            "Tu es l'assistant de l'entraîneur des défenseurs. Propose des axes d'amélioration du secteur défensif " +
            "et des exercices concrets adaptés au contexte fourni. " + JsonContract,
        UserRole.MidfieldCoach =>
            "Tu es l'assistant de l'entraîneur du milieu de terrain. Propose des axes d'amélioration du secteur médian " +
            "et des exercices concrets adaptés au contexte fourni. " + JsonContract,
        UserRole.AttackerCoach =>
            "Tu es l'assistant de l'entraîneur des attaquants. Propose des axes d'amélioration du secteur offensif " +
            "et des exercices concrets adaptés au contexte fourni. " + JsonContract,
        UserRole.HeadCoach =>
            "Tu es l'assistant de l'entraîneur principal. Produis une synthèse globale et les priorités de travail " +
            "à partir du contexte fourni, en restant concret et actionnable. " + JsonContract,
        UserRole.President or UserRole.VicePresident =>
            "Tu es l'assistant de la direction du club. Produis une synthèse exécutive de l'effectif à partir des " +
            "indicateurs agrégés fournis, avec les priorités pour le staff. Aucune donnée individuelle nominative. " + JsonContract,
        UserRole.Analyst or UserRole.Scout =>
            "Tu es l'assistant d'analyse du club. Liste les points à observer dans le jeu à partir du contexte fourni, " +
            "sans inventer de statistiques ni de notes chiffrées. " + JsonContract,
        _ =>
            "Tu es un assistant d'aide à la décision pour le staff d'un club de football. " +
            "Réponds à partir du contexte fourni, de façon concrète et prudente. " + JsonContract
    };

    // Instructions liees aux modeles de demande preconfigures (cles de l'interface)
    public static string TemplateInstruction(string templateKey) => templateKey switch
    {
        "seance_physique" => "Modèle demandé : plan de séance physique (objectifs, exercices, durées indicatives, signaux d'arrêt).",
        "charge_recuperation" => "Modèle demandé : analyse de la charge récente et recommandations de récupération.",
        "synthese_risque" => "Modèle demandé : synthèse de risque et points de vigilance.",
        "axes_amelioration" => "Modèle demandé : axes d'amélioration du secteur et exercices.",
        "synthese_effectif" => "Modèle demandé : synthèse exécutive de l'effectif et priorités.",
        "synthese_globale" => "Modèle demandé : synthèse globale, priorités de travail et points de vigilance.",
        "points_observation" => "Modèle demandé : points à observer dans le jeu.",
        _ => "Modèle demandé : réponse libre à la question du staff."
    };

    public static (string SystemPrompt, string UserText) Build(UserRole role, string contextText,
        string templateKey, string question)
    {
        var userText =
            "Contexte anonymisé fourni par l'application :\n" + contextText + "\n" +
            TemplateInstruction(templateKey) + "\n" +
            (string.IsNullOrWhiteSpace(question) ? "" : $"Question du staff : {question.Trim()}");
        return (SystemPromptFor(role), userText);
    }
}
