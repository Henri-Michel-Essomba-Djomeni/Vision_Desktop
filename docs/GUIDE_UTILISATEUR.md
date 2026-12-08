# Guide utilisateur — Vision

Application de bureau (Windows) de gestion de carrière de footballeur et de détection de talents. Données 100 % locales (SQLite). Ce guide explique chaque écran **par rôle**, puis comment saisir chaque type de donnée avec les validations réelles de l'application.

## Comptes de démonstration

| Compte | Mot de passe | Rôle |
|---|---|---|
| `admin` | `Vision2026!` | Administrateur |
| `coach` | `Coach2026!` | Entraîneur principal |
| `coach.gardiens` / `coach.defense` / `coach.milieu` / `coach.attaque` | `Gardiens2026!` / `Defense2026!` / `Milieu2026!` / `Attaque2026!` | Coachs de poste |
| `prepa` | `Prepa2026!` | Préparateur physique |
| `medecin` | `Medecin2026!` | Médecin |
| `scout` | `Scout2026!` | Recruteur |
| `analyste` | `Analyste2026!` | Analyste |
| `president` / `vp` | `President2026!` / `Vice2026!` | Président / Vice-président |
| `joueur.<nom>.<nom>.n` | `Joueur2026!` | Joueur (son propre portail) |

La plupart des comptes imposent un changement de mot de passe à la première connexion.

---

## Les écrans, par rôle

### Administrateur (`admin`)
Tous les écrans, plus : **Utilisateurs** (créer des comptes, comptes joueurs en masse), **Paramètres** (pondérations et seuils de scoring, intégrations Telegram/IA/YouTube, **Données** : sauvegarde, restauration, réinitialisation), publication des compositions, sondages.

### Entraîneur principal (`coach`)
Tableau de bord complet, joueurs, détection de talents, comparateur, matchs, shortlists, rapports (PDF + lecture vocale), vidéos et analyse IA, tactique (proposer **et publier**), sondages, assistant IA. C'est lui qui publie les compositions à l'équipe.

### Coach de poste (`coach.gardiens`, etc.)
Même périmètre que l'entraîneur principal mais **limité à son secteur** : le coach des gardiens ne voit que les gardiens (fiche, évaluations, vidéos, compositions qu'il propose). Il crée des **propositions** de composition (statut Proposal) visibles par le HeadCoach ; il ne peut pas publier. Il peut créer des sondages et des séances uniquement pour ses postes.

### Préparateur physique (`prepa`)
Joueurs (lecture complète), évaluations physiques, matchs, médical (statut des blessures), séances d'entraînement (il les crée pour tous les postes, avec notification aux joueurs ciblés), notifications. Pas d'accès aux montants des contrats ni aux vidéos.

### Médecin (`medecin`)
Écran **Médical** (blessures de tous les joueurs : saisie, retour prévu, retour réel), lecture des fiches joueurs limitée au médical, notifications médicales automatiques (retour de blessure proche). Aucun accès aux contrats financiers ni aux vidéos. Le risque de blessure calculé (fiche joueur) s'appuie sur ses saisies.

### Recruteur / Scout (`scout`)
Joueurs suivis, création d'évaluations, shortlists, détection de talents, vidéos, sondages. Idéal en déplacement : l'écran principal est la fiche joueur avec le détail du calcul.

### Analyste (`analyste`)
Joueurs, comparateur, rapports, vidéos + analyse IA, tactique (propositions), sondages, assistant IA. Le profil « données » de l'équipe.

### Président / Vice-président
Vue d'ensemble : tableau de bord, joueurs, détection, comparateur, médical en lecture, contrats (dates ; montants selon permission), publications/promotion, vote aux sondages. Ne modifie pas les données sportives courantes.

### Joueur (portail « Mon espace »)
Menu réduit, **uniquement ses données** :
- **Mon évolution** : période 7 j / 30 j / saison, variations de niveau (vert/rouge/neutre), courbe, calendrier d'activité façon GitHub (infobulle au survol)
- **Mon profil** : anneaux, radar, points forts/faibles (sans blessures détaillées ni notes internes), lecture vocale
- **Mon équipe** : prochaine composition publiée qui le concerne (terrain en lecture seule, sa position surlignée, sa consigne), prochaines séances, stratégies publiées
- **Mes comparaisons** : benchmark anonyme (voir GUIDE_CALCULS §9), phrases déterministes + reformulation IA optionnelle
- **Mes matchs**, **Mes évaluations** (résultats et axes, pas les commentaires internes), **Mes objectifs** (il peut mettre à jour sa progression), **Mes vidéos** (uniquement les clips que le staff a marqués visibles pour lui), **Mes sondages** publiés, **Notifications** (+ liaison Telegram)

---

## Ajouter chaque donnée (champs et validations réelles)

### Un joueur (Joueurs > Nouveau, ou Importer en CSV)
Prénom et nom **obligatoires** ; date de naissance obligatoire et **dans le passé** ; taille **140–220 cm** ; poids **40–130 kg** ; poste principal obligatoire (8 postes) ; pied : Droit/Gauche/Les deux ; club depuis la liste ; statut initial « Suivi ». Erreurs affichées sous le formulaire, enregistrement bloqué tant qu'elles existent.

**Import CSV** (Joueurs > Importer) : colonnes `Prénom,Nom,Date de naissance (jj/MM/aaaa),Nationalité,Taille (cm),Poids (kg),Pied,Poste,Club`. L'aperçu liste chaque ligne (valide / doublon ignoré / rejeté avec la raison) avant import ; un **doublon** = même nom + même prénom + même date de naissance qu'un joueur existant ou une ligne précédente. Âge accepté : 10–45 ans ; poste reconnu en libellé français (Gardien, Défenseur central, Latéral, Milieu défensif, Milieu central, Milieu offensif, Ailier, Attaquant) ou en nom technique ; le club doit exister (sinon ligne rejetée avec la raison).

### Une évaluation (fiche joueur > Nouvelle évaluation)
Contexte : Match / Entraînement / Vidéo. **22 attributs notés de 0 à 100**, en quatre groupes :
- **Techniques** : Finition, Passe, Dribble, Contrôle de balle, Centre
- **Physiques** : Vitesse, Endurance, Force, Agilité, Détente
- **Mentaux** : Vision, Décision, Sang-froid, Volume de travail, Leadership
- **Défensifs** : Tacle, Marquage, Interception — **Gardien** : Réflexes, Prise de balle, Jeu aérien/commandement, Distribution

Comment noter juste : notez **relativement au niveau du poste**, pas dans l'absolu. Seuls les attributs pondérés du poste comptent dans le CA (Paramètres > Pondérations) — un ailier noté à 90 en marquage ne change rien. L'écran affiche un **niveau estimé** en direct avant d'enregistrer. Pré-remplissage possible depuis la dernière évaluation ou un préréglage (pré-analyse vidéo).

### Un match (fiche joueur > Ajouter un match)
Adversaire **obligatoire** ; minutes jouées **0–130** ; note **0–10** ; buts, passes décisives, tirs, tirs cadrés, passes clés, passes tentées/réussies, dribbles, tacles, interceptions (gardiens : arrêts, buts encaissés) ; cartons. Seuls les matchs d'au moins 20 minutes entrent dans la performance (10 derniers retenus).

### Une blessure (Médical)
Type et zone du corps **obligatoires** ; sévérité (Légère/Modérée/Grave) ; date de début ; retour prévu (ne peut pas précéder le début) ; retour réel (vide = blessure active). Ces données alimentent le risque de blessure et la disponibilité tactique.

### Un contrat
Club, dates (**la fin ne peut pas précéder le début**), salaire annuel et clause libératoire (montants masqués pour les rôles sans permission finance). Les alertes de fin de contrat (< 6 mois) partent automatiquement en notifications.

### Une étape de carrière
Club obligatoire ; dates (**fin ≥ début** si renseignée) ; type (Formation, Permanent, Prêt, Transfert libre) ; apparitions et buts ; indemnité optionnelle.

### Un objectif
Titre **obligatoire** ; catégorie (Sportif, Physique, Formation, Contrat) ; échéance ; progression 0–100 % (100 % = atteint). Le joueur peut mettre à jour la progression de **ses** objectifs depuis Mon espace > Mes objectifs.

### Une vidéo (Vidéos > Importer, ou fiche joueur)
- **Consentement obligatoire** (case à cocher) ; pour un **mineur**, la note de consentement (qui a consenti : joueur ou tuteur légal) est obligatoire
- Formats acceptés : **mp4, mov, avi, mkv** ; taille max **2 Go** (configurable)
- Marqueurs horodatés au clavier sur le lecteur : **D** dribble, **P** passe, **T** tir, **X** défense, **E** erreur, **G** but, **N** note — statistiques en direct
- **Analyse IA** : images extraites toutes les 4 s (max 20), résultat présenté comme « Analyse indicative, à valider par le staff » ; nécessite une clé API (Paramètres > Intégrations) ou le mode démonstration
- Découpe de clips, comparaison côte à côte, conversion MP4 si le codec n'est pas lu
- **Visible par le joueur** : case sur la page du lecteur — le clip n'apparaît dans Mon espace que si le staff l'a coché

### Une notification (Envoyer une notification)
Destinataires dans votre portée ; titre **80 caractères max**, message **500 caractères max** ; type (Message/Séance/Consigne) et priorité ; aperçu des joueurs sans compte et, si Telegram est coché, sans compte lié. L'envoi in-app réussit toujours, même si Telegram échoue.

### Une composition (Tactique)
Choisissez la formation, glissez les joueurs sur le terrain (ou **Proposer le onze**), désignez le capitaine, écrivez les consignes (200 caractères par poste maximum). Le validateur exige **11 titulaires, un seul gardien, aucun doublon, un capitaine** ; un joueur indisponible aligné produit un **avertissement orange** (pas un blocage). Enregistrez (brouillon pour le HeadCoach, proposition pour les coachs de poste), puis **Publier à l'équipe** (HeadCoach/Admin) : le dialogue indique combien de joueurs seront notifiés.

### Un sondage (Sondages)
Question **obligatoire (500 car. max)**, **2 à 6 choix distincts**, clôture optionnelle (date future), visible par le joueur (après clôture) ou non, vote anonyme ou nominatif. Un seul vote par personne ; résultats en barres avec consensus (« 7 votes sur 9 pour Titulariser »). Le joueur ne voit que les sondages visibles **et clos**, jamais qui a voté.

---

## Obtenir un score fiable : l'ordre conseillé

1. **Créer le joueur** avec ses vrais poste, taille, pied.
2. **3 évaluations** (confiance) espacées (match/entraînement/vidéo) — noter les attributs du poste avec soin.
3. **10 matchs** d'au moins 20 minutes (idéalement 900 minutes cumulées) pour une performance pleine.
4. **Blessures** à jour (le risque et la disponibilité en dépendent).
5. Vérifier le détail du calcul (fiche joueur > **Voir le détail du calcul**) : si le CA semble faux, la section Niveau actuel montre chaque évaluation, ses poids et ses produits.

Avec moins de données, les scores restent affichés mais la **confiance** baisse et la recommandation devient prudente (« Données à compléter »).

## Messages d'erreur courants

| Message | Cause | Solution |
|---|---|---|
| « La taille doit être comprise entre 140 et 220 cm » | Saisie hors plage | Corriger la valeur |
| « Un même joueur ne peut pas occuper deux postes » | Doublon dans la composition | Retirer le joueur d'un des deux postes (clic droit) |
| « Swap impossible / déjà voté pour ce sondage » | Double vote | Un vote par personne et par sondage |
| « Consentement non confirmé » | Import vidéo sans la case cochée | Cocher le consentement (et la note pour un mineur) |
| « Extension « .xxx » non prise en charge » | Format vidéo refusé | Convertir en mp4/mov/avi/mkv |
| « Aucune voix française installée » | Lecture vocale impossible | Paramètres Windows > Heure et langue > Voix : ajouter une voix française |
| « Clé API absente » | Analyse IA sans fournisseur configuré | Paramètres > Intégrations (Admin), ou activer le mode démonstration |
| « Accès refusé à ce joueur » | Hors de votre portée (poste) | Vous ne pouvez agir que sur les joueurs de votre secteur |
| « Échantillon insuffisant » | Benchmark : moins de 5 comparables même élargi | Normal : peu de joueurs du même profil encore saisis |
