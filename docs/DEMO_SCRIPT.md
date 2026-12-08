# Script de démonstration — 12 minutes

Objectif : montrer le parcours complet « détecter → évaluer → comparer → publier », avec les bons comptes et les phrases clés. Base de démonstration : 140 joueurs seedés, comptes ci-dessous (voir GUIDE_UTILISATEUR § Comptes de démonstration).

## Minute 0–1 — Ouverture (compte `admin`)
- Lancer l'application. *(Si premier lancement : écran sombre « Préparation des données… », puis la fenêtre de connexion.)*
- Se connecter en `admin`.
- **Phrase clé** : « Vision est une application de bureau locale : les données ne quittent jamais la machine, sauf les envois que l'utilisateur déclenche explicitement. »
- Ouvrir **À propos** (Paramètres > À propos) : version 1.0.0, projet KEYCE, licences tierces, dossiers de données.

## Minute 1–3 — Détecter (compte `coach`, Entraîneur principal)
- **Détection de talents** : filtrer « moins de 21 ans, potentiel ≥ 80 ».
- Ouvrir **Franck Biyik** (ailier, 18 ans) : anneaux, radar, justification.
- **« Voir le détail du calcul »** : montrer les 3 évaluations (75,7 / 71,5 / 67,7), le CA 72,85, le potentiel 86,85 (marge d'âge 18 ans + tendance), la performance 87,65, le score de talent 80,75, la règle Pépite gagnante.
- **Phrase clé** : « Chaque chiffre est défendable : le détail montre les poids, les valeurs et les formules, en français. »
- Lancer la **lecture vocale** (« Écouter »).

## Minute 3–5 — Évaluer et comparer (compte `scout`)
- **Nouvelle évaluation** sur un ailier : noter les attributs, le niveau estimé bouge en direct.
- **Comparateur** : deux joueurs côte à côte, radar superposé.
- **Rapports > Exporter en PDF** : le rapport complet avec radar.
- **Phrase clé** : « Le scout saisit sur le terrain ; le score se recalcule partout, avec la justification. »

## Minute 5–7 — Tactique (compte `coach.gardiens`, puis `coach`)
- `coach.gardiens` : écran **Tactique**, panneau limité aux gardiens ; **Proposer le onze** (les autres postes restent vides faute de portée — c'est voulu).
- Repasser en `coach` : **Tactique > Proposer le onze**, ajuster un joueur au glisser-déposer, désigner le capitaine, consigne sur un poste.
- **Publier à l'équipe** : le dialogue annonce « X joueurs seront notifiés, Y sans compte ». Confirmer.
- **Phrase clé** : « Les coachs de poste proposent, le HeadCoach publie : les joueurs concernés reçoivent leur poste et leur consigne. »

## Minute 7–9 — Portail joueur (compte `joueur.…`)
- Se connecter avec un compte joueur présent dans la composition publiée.
- **Mon équipe** : terrain en lecture seule, position surlignée, consigne ; séances à venir.
- **Mes comparaisons** : « Parmi les ailiers de 17 à 19 ans (échantillon de N joueurs), ton niveau actuel est dans les … » ; barres de percentiles ; bouton Écouter.
- **Phrase clé** : « Le joueur se situe sans jamais voir le nom d'un autre joueur : que des agrégats, avec un minimum de 5 comparables. »

## Minute 9–10 — Sondages et notifications (compte `coach`)
- **Sondages > Nouveau** : « Faut-il titulariser Franck Biyik ? », 2 choix, visible par le joueur. Voter, voir les barres et le consensus.
- **Envoyer une notification** aux joueurs : aperçu des comptes manquants.
- **Phrase clé** : « Les sondages et notifications respectent la portée : on ne peut notifier que ses joueurs. »

## Minute 10–11 — Vidéo + IA (compte `analyste`)
- **Vidéos** : ouvrir un clip, marqueurs D/P/T/X/G/E/N au clavier, statistiques en direct.
- **Analyser avec l'IA** (ou mode démonstration si pas de clé) : bandeau « Analyse indicative, à valider par le staff ».
- **Phrase clé** : « L'IA ne calcule pas les scores : elle commente des images, le staff garde la main. »

## Minute 11–12 — Données et clôture (compte `admin`)
- **Paramètres > Données** : « Créer une sauvegarde » (fichier `.visionbackup`, sans les secrets).
- **Phrase clé** : « Sauvegarde, restauration vérifiée et réinitialisation sont réservées à l'administrateur et auditées. »
- Conclure : « 335 tests automatisés verts, démarrage en moins de 5 secondes, installateur par utilisateur sans droits administrateur. »

---

## Les 10 questions probables du jury (réponses courtes)

1. **Comment le score de talent est-il calculé ?** — 45 % niveau actuel + 30 % potentiel + 25 % performance (renormalisés sans performance). Le détail est affichable pour chaque joueur.
2. **Comment évitez-vous les notes subjectives ?** — Les poids par poste sont explicites et modifiables (Paramètres) ; chaque évaluation est tracée (qui, quand, contexte) et le calcul est rejouable à l'écran.
3. **Les données des joueurs sont-elles protégées ?** — Base locale SQLite, mots de passe hachés BCrypt, secrets chiffrés DPAPI hors base, aucun envoi réseau sauf Telegram/IA/YouTube explicitement configurés, avec accord de confidentialité par fournisseur.
4. **Que se passe-t-il si l'IA n'a pas de clé ?** — Mode démonstration fictif étiqueté, ou repli sur les gabarits déterministes (benchmark, justifications). L'application reste pleinement fonctionnelle hors ligne.
5. **Le benchmark révèle-t-il l'identité des autres joueurs ?** — Non : agrégats uniquement (moyenne, médiane, percentile), cohorte d'au moins 5 joueurs sinon élargissement signalé, vérifié par un test par réflexion.
6. **Qui peut voir quoi ?** — Matrice de permissions par rôle appliquée **dans les services** (pas seulement l'interface) : coachs de poste limités à leur secteur, joueur limité à son profil, médecin/pour les finances cloisonné. Test de parcours par rôle dans la suite.
7. **Pourquoi WPF et pas une application web ?** — Bureau hors ligne pour les académies/clubs au terrain : vidéo locale (FFmpeg), lecture vocale système, installation par utilisateur sans serveur. L'architecture (domaine pur + moteur testé) rendrait un portage web simple.
8. **Comment sont gérées les blessures dans la sélection ?** — Un joueur blessé est Indisponible (jamais proposé), risque élevé ou charge > 270 min/7 j = Réserve pénalisée ; l'alignement d'un indisponible reste possible mais en avertissement orange, pas en blocage.
9. **Que se passe-t-il si la base est corrompue ou perdue ?** — Sauvegardes `.visionbackup` (VACUUM INTO), restauration avec vérification d'intégrité et sauvegarde automatique préalable, journal d'audit. La base se recrée par migrations au premier lancement.
10. **Quelles sont les limites connues ?** — Pas de synchronisation multi-postes (base locale par machine), analyse vidéo qualitative (pas de tracking automatique), apps YouTube non vérifiées limitées en visibilité, démarrage complet à froid ~17–30 s sur machine lente (migrations + seeds) contre ~4 s en régime établi.
