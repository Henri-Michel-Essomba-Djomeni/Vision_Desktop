# VISION V2 — Cahier des charges d'évolution (à exécuter par OpenCode)

> Projet : Vision (WPF .NET 10, MVVM, SQLite/EF Core). Auteur : Essomba Djomeni Henri Michel (Sperline).
> Ce document **complète** le cahier des charges initial et `AGENT.md`. Il ne remplace rien : l'architecture
> Domain / Application / Infrastructure / Desktop, les noms existants et le moteur de scoring restent intacts.
> L'interface reste en français, le code en anglais, les commentaires de code courts, en français.

---

## 0. Règles de travail (obligatoires)

1. Lire `AGENT.md`, `PROGRESS.md` puis ce fichier. Exécuter les phases du §13 **dans l'ordre, une seule à la fois**.
2. Fin de chaque phase : `dotnet build` sans erreur, `dotnet test` vert, commit sur `dev`
   (`type(portée): description`), mise à jour de `PROGRESS.md` (phase, fichier en cours, prochaine action, erreurs connues).
3. Ne jamais casser l'existant : les 41 tests du moteur de scoring doivent rester verts. Toute règle métier nouvelle
   (permissions, composition du onze, parsing de la réponse IA) est en C# pur dans `Vision.Application` et **testée**.
4. Aucune logique métier dans les vues. Les permissions sont **appliquées dans les services**, jamais seulement
   en masquant des boutons (voir §3.4).
5. Aucune clé d'API, aucun mot de passe réel dans le dépôt. Secrets : voir §11.
6. Code complet, jamais de morceaux avec des points de suspension. Chaque fichier avec son chemin exact.
7. Si une limite de contexte approche : terminer le fichier en cours, mettre à jour `PROGRESS.md`, dire exactement où reprendre.
8. Un point impossible ou risqué (clé manquante, droits d'une API, codec absent) : **ne pas simuler en silence**.
   Implémenter le repli prévu dans ce document et afficher un message clair à l'utilisateur.

Priorités : **[MUST]** indispensable pour la présentation, **[SHOULD]** si le temps le permet, **[COULD]** bonus.

---

## 1. Correctifs d'interface (PHASE 12 — [MUST], à faire avant toute nouvelle fonctionnalité)

Ces défauts sont visibles sur **presque tous les écrans**. Cause racine d'abord, puis correctif.

### BUG-01 — Listes déroulantes qui affichent `Option { Label = Tous les postes, Value = ... }`

Écrans touchés : Joueurs (filtres), Détection de talents, Comparateur, Carrière, Médical, Matchs, Rapports, Paramètres.

- **Cause** : le `ComboBox` utilise un template personnalisé dont le `ContentPresenter` affiche
  `SelectionBoxItem` sans `ItemTemplate` ni `DisplayMemberPath`. WPF appelle alors `ToString()` sur l'objet,
  et le `record Option<T>` génère `Option { Label = ..., Value = ... }`.
- **Correctif (les deux)** :
  1. Dans `record Option<T>(string Label, T Value)` ajouter `public override string ToString() => Label;`
     (un `record` autorise de redéfinir `ToString`). Faire de même pour tout autre record/classe utilisé
     comme élément de liste (joueurs, clubs, shortlists, formations).
  2. Dans le style implicite de `ComboBox` (`Themes/Styles.xaml`), garder `SelectionBoxItem` mais s'assurer que
     chaque `ComboBox` de l'application a soit `DisplayMemberPath="Label"`, soit hérite de `ToString()`.
- **Critère d'acceptation** : aucune occurrence de la chaîne `Option {` dans l'interface ; recherche dans le code
  des `ComboBox` sans `SelectedValuePath` cohérent ; capture de chaque écran avec liste déroulante ouverte.

### BUG-02 — Texte sombre illisible sur fond sombre (contrôles non stylés)

Constaté : cases à cocher (« Potentiel élevé uniquement », « Exclure le risque élevé »), boutons « Voir la fiche »,
« Ajouter à une shortlist », « Fiche », « Retirer », « Voir » dans les listes, lignes « Fiche » sous les barres de risque,
liste des shortlists (fond gris/blanc), champs de date (fond blanc, texte anglais `Select a date`), boîtes `MessageBox`
système (fond blanc, ex. « Export PDF »).

- **Cause** : ces contrôles utilisent le style Windows par défaut (texte noir, fond clair).
- **Correctif** : créer des **styles implicites** (sans `x:Key`) pour tout contrôle utilisé, afin qu'aucun contrôle
  ne puisse retomber sur les couleurs système : `Button` (style de base = fantôme lisible), `LinkButton`
  (bouton texte vert/bleu avec soulignement au survol, pour « Voir la fiche », « Fiche », « Retirer »),
  `CheckBox` et `RadioButton` (cases arrondies, coche verte, texte `Brush.Text`), `ToggleSwitch` (pour les
  interrupteurs), `ListBox`/`ListBoxItem` (survol `Surface2`, sélection `PrimaryTint`, jamais de fond blanc),
  `Calendar`/`DatePicker`, `ContextMenu`/`MenuItem`, `Expander`, `GroupBox`, `TextBlock` par défaut (couleur `Brush.Text`).
- **DatePicker** : le filigrane `Select a date` vient de la langue de l'OS (il n'est pas corrigé par `Language`).
  Créer un contrôle `DateField` (TextBox au format `jj/MM/aaaa`, bouton calendrier, `Popup` avec `Calendar` stylé)
  et remplacer **tous** les `DatePicker`. Fixer aussi la culture globale :
  `CultureInfo.DefaultThreadCurrentCulture = new("fr-FR")` et
  `FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("fr-FR")))`.
- **Boîtes de dialogue** : remplacer `MessageBox` par un `DialogService.ShowMessage/Confirm` en fenêtre sombre
  (même thème, icône, bouton principal vert, bouton annuler fantôme). Aucun `MessageBox.Show` ne doit subsister.
- **Barre de titre blanche** : appliquer le mode sombre natif (Windows 10 20H1+/11) via
  `DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref int 1, 4)` sur la fenêtre principale
  et les dialogues ; sous Windows 11, `DWMWA_CAPTION_COLOR (35)` pour la couleur `Background`. Prévoir un repli silencieux
  si l'appel échoue.

### BUG-03 — Couleurs sémantiques fausses ou incohérentes

- « Risque faible » s'affiche en **orange** (Détection de talents) : le risque **faible doit être vert**,
  modéré orange, élevé rouge.
- Médical : la barre de risque est **verte même à 93/100** (Junior Ndongo). La couleur de la barre doit suivre le niveau
  (vert < seuil modéré, orange, rouge ≥ seuil élevé). Le `ProgressBar` doit accepter une `Brush` (propriété attachée
  ou `Foreground`) au lieu d'un vert codé en dur.
- Définir **une seule table de correspondance** `Mappers` (et l'utiliser partout) :

| Concept | Valeur | Couleur / Badge |
|---|---|---|
| Score ≥ 80 | excellent | vert `Success` |
| Score 65–79 | bon | bleu `Info` |
| Score 50–64 | moyen | orange `Warning` |
| Score < 50 | faible | rouge `Danger` |
| Risque blessure | Faible / Modéré / Élevé | vert / orange / rouge |
| Confiance | ≥ 0,5 / < 0,5 | vert / orange (+ icône d'alerte) |
| Recommandation | Recruter / Suivre de près / Observer / Compléter les données / Écarter | vert / bleu / gris / orange / rouge |
| Profil | Pépite / Élite / Jeune à suivre / Titulaire / Rotation / Limité | vert / bleu / bleu clair / gris / orange / rouge |
| Statut contrat | > 6 mois / < 6 mois / expiré | vert / orange / rouge |
| Gravité blessure | Légère / Modérée / Grave | vert / orange / rouge |

- **Lisibilité** : contraste texte/fond ≥ **4,5:1** (WCAG AA) pour le texte courant, ≥ 3:1 pour les grands chiffres
  et icônes. Ne jamais encoder une information par la seule couleur : ajouter une icône ou un libellé.
  Taille minimale du texte courant 13 px (les légendes de 11 px restent réservées aux métadonnées).
  Vérifier chaque badge sur fond de carte (les badges à fond translucide doivent rester lisibles).

### BUG-04 — Comparateur : radar vide, message d'erreur faux

Capture : trois joueurs sont sélectionnés, mais le radar est vide et le message rouge dit
« Sélectionnez au moins deux joueurs pour comparer ».

- Cause probable : comparaison de l'`Option` sélectionnée (égalité de référence/`Guid.Empty`) ou comparaison non
  déclenchée. Corriger : lier `SelectedValue` (Guid?) et non `SelectedItem`, lancer `CompareCommand` automatiquement
  à chaque changement de sélection, et ne pas afficher le message d'erreur quand 2 joueurs ou plus sont choisis.
- Ajouter un test sur `ComparisonService` (2 et 3 joueurs, mêmes joueurs en double refusés).
- Critère : radar superposé, légende colorée, barre « Attributs gagnés », tableau des écarts visibles dès la sélection.

### BUG-05 — Mise en page et détails

- **Joueurs** : le bouton « Nouveau joueur » apparaît **deux fois** (barre du haut et page). Garder celui de la barre
  du haut (action globale) et retirer le doublon de la page. La colonne « Nom » est tronquée (`Ulrich Tcha…`) :
  largeur minimale 200 px + infobulle. Les en-têtes de colonnes ne sont pas alignés avec les cellules : aligner
  (`Padding` identique dans `DataGridColumnHeader` et `DataGridCell`).
- **Détection de talents** : « Voir la fiche » / « Ajouter à une shortlist » illisibles (BUG-02) ; le slider « Âge
  maximum » affiche « 15 ans » à gauche et « 40 ans » décalé à droite : aligner sur les deux extrémités du slider.
- **Carrière** : le tableau « Contrats » est vide sans message → afficher un état vide (« Aucun contrat enregistré »).
  Le badge « Transfert » est appliqué à toutes les étapes : afficher le vrai type (Formation, Définitif, Prêt,
  Transfert libre) avec une couleur par type.
- **Médical** : « Blessures actives » est vide sans message → état vide (« Aucune blessure active »).
  Les lignes « Fiche » sous les barres de risque doivent être des `LinkButton` lisibles, et la liste triée par
  risque décroissant.
- **Matchs** : « Voir » illisible ; 449 lignes → ajouter pagination ou virtualisation (`VirtualizingStackPanel`,
  `EnableRowVirtualization`).
- **Shortlists** : la liste des listes utilise un `ListBox` blanc/gris (BUG-02) ; boutons « Fiche » / « Retirer » illisibles.
- **Rapports** : la justification est affichée comme un **seul paragraphe** séparé par « · » (voir §8) ; le message
  de confirmation d'export doit proposer « Ouvrir le fichier » et « Ouvrir le dossier ».
- **Barre latérale** : le nom « Administrate… » est tronqué ; utiliser `TextTrimming` + `ToolTip` et un nom d'affichage plus court.
- **Cloche** : voir §6 (elle ne fait rien aujourd'hui).

**Critère de fin de phase 12** : une capture de chaque écran (11 écrans + 3 dialogues) sans texte illisible, sans
`Option {`, sans fond blanc. Ajouter `docs/ui-checklist.md` listant les écrans vérifiés.

---

## 2. Vue d'ensemble de la V2

| # | Module | Priorité |
|---|---|---|
| 12 | Correctifs d'interface et design system | MUST |
| 13 | Comptes, rôles, permissions, gestion des utilisateurs | MUST |
| 14 | Centre de notifications (cloche) et canaux d'envoi | MUST |
| 15 | Justification redesign + Rapport + assistant vocal | MUST |
| 16 | Portail joueur : progression, sondages, comparables | SHOULD |
| 17 | Tactique : formations, onze, stratégies | SHOULD |
| 18 | Vidéos : import, enregistrement, lecture, marqueurs, clips | MUST |
| 19 | Analyse IA des vidéos + assistant IA par rôle | MUST |
| 20 | Promotion du joueur et publication (YouTube, Facebook, pack) | MUST (pack + YouTube), COULD (le reste) |
| 21 | Finitions, tests, documentation, démo | MUST |

---

## 3. Comptes, rôles et permissions (PHASE 13 — [MUST])

Un seul compte administrateur n'est pas réaliste pour un club. Chaque membre du club a son compte et ne voit que ce
qui concerne son métier.

### 3.1 Rôles

Étendre `UserRole` (en conservant `Admin` et `Scout`) :

`Admin`, `President`, `VicePresident`, `HeadCoach`, `GoalkeeperCoach`, `DefenderCoach`, `MidfieldCoach`,
`AttackerCoach`, `FitnessCoach` (préparateur physique), `Doctor`, `Scout`, `Analyst`, `Player`.

Étendre `User` : `PlayerId?` (lien vers `Player` pour le rôle `Player`), `Email?`, `Phone?`, `IsActive` (bool),
`MustChangePassword` (bool), `LastLoginAt?`, `TelegramChatId?` (voir §6.3).

### 3.2 Portée des données par rôle

| Rôle | Joueurs visibles | Peut modifier |
|---|---|---|
| Admin | tous | tout, y compris utilisateurs et paramètres de scoring |
| President / VicePresident | tous (lecture), contrats et finances inclus | rien de sportif ; valide/lit les rapports |
| HeadCoach (chef du staff sportif) | **tous les joueurs et tout ce que voient les autres coachs, le préparateur physique, l'analyste, le scout et le médecin (lecture du volet médical)** | évaluations, matchs, tactique, notifications, vidéos, séances ; peut aussi agir à la place d'un coach de poste |
| GoalkeeperCoach | postes `Goalkeeper` | évaluations/vidéos/notes de ses joueurs |
| DefenderCoach | `CentreBack`, `FullBack` | idem |
| MidfieldCoach | `DefensiveMid`, `CentralMid`, `AttackingMid` | idem |
| AttackerCoach | `Winger`, `Striker` | idem |
| FitnessCoach | tous, attributs physiques + blessures (lecture) | séances d'entraînement physique, notifications |
| Doctor | tous, **uniquement le volet médical** (blessures, risque, disponibilité) | blessures, retours, avis médical |
| Scout | joueurs suivis / cibles | évaluations, shortlists, vidéos |
| Analyst | tous (lecture), vidéos et statistiques | analyses vidéo, marqueurs, rapports |
| Player | **uniquement lui-même** | ses objectifs, ses notes personnelles, accusés de lecture |

**Principe de hiérarchie (obligatoire)** : le `HeadCoach` est le chef. Ses permissions sont un **sur-ensemble** de celles de
`GoalkeeperCoach`, `DefenderCoach`, `MidfieldCoach`, `AttackerCoach`, `FitnessCoach`, `Scout` et `Analyst`, plus la
**lecture** du volet médical (il ne modifie pas un diagnostic : réservé au `Doctor` et à l'`Admin`) et la lecture
des contrats sans montants détaillés. Il ne gère pas les utilisateurs ni les paramètres techniques de scoring (`Admin`).
`IPermissionService` doit exposer `PermissionsFor(role)` ; **test obligatoire** : pour chaque rôle R parmi les
coachs de poste, le préparateur physique, le scout et l'analyste, `PermissionsFor(HeadCoach)` contient toutes les
permissions de R et `AllowedPositions(HeadCoach)` contient toutes les positions.

### 3.3 Matrice des permissions

Créer `enum Permission` et `IPermissionService` dans `Vision.Application` (règles pures, testées).

| Permission | Adm | Prés/VP | Chef | Coach poste | Prépa | Méd | Scout | Analyste | Joueur |
|---|---|---|---|---|---|---|---|---|---|
| ManageUsers | ✔ | ✖ | ✖ | ✖ | ✖ | ✖ | ✖ | ✖ | ✖ |
| ViewAllPlayers | ✔ | ✔ | ✔ | ◐ (son secteur) | ✔ | ◐ (médical) | ◐ | ✔ | ✖ (soi-même) |
| CreateEvaluation | ✔ | ✖ | ✔ | ◐ (son secteur) | ◐ (physique) | ✖ | ✔ | ✖ | ✖ |
| ViewMedical | ✔ | ✔ | ✔ | ◐ (statut seul) | ✔ | ✔ | ✖ | ✖ | ◐ (soi) |
| EditMedical | ✔ | ✖ | ✖ | ✖ | ✖ | ✔ | ✖ | ✖ | ✖ |
| ViewContractsFinance | ✔ | ✔ | ◐ | ✖ | ✖ | ✖ | ✖ | ✖ | ◐ (soi) |
| ManageTactics | ✔ | ✖ | ✔ | ◐ (propose) | ✖ | ✖ | ✖ | ◐ | ✖ |
| ViewPublishedLineup | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✖ | ✔ | ✔ |
| UploadVideos | ✔ | ✖ | ✔ | ✔ | ✖ | ✖ | ✔ | ✔ | ✖ |
| RunVideoAnalysis | ✔ | ✖ | ✔ | ✔ | ✖ | ✖ | ✔ | ✔ | ✖ |
| PublishSocial | ✔ | ✔ | ✔ | ✖ | ✖ | ✖ | ✖ | ✖ | ✖ |
| SendNotifications | ✔ | ✔ | ✔ | ◐ (son secteur) | ✔ | ◐ (médical) | ✖ | ✖ | ✖ |
| EditScoringSettings | ✔ | ✖ | ✖ | ✖ | ✖ | ✖ | ✖ | ✖ | ✖ |
| CreatePolls / Vote | ✔ | ✔ vote | ✔ | ✔ | ✔ vote | ✔ vote | ✔ | ✔ vote | ✖ (voit les résultats publiés) |

Légende : ✔ oui, ✖ non, ◐ partiel (restreint à la portée décrite au §3.2).

### 3.4 Application technique (jamais seulement dans l'interface)

- `ICurrentUserContext` (singleton) : utilisateur courant, rôle, `PlayerId`, `Can(Permission)`, `AllowedPositions`.
- Chaque service (`PlayerService`, `EvaluationService`, `InjuryService`, `VideoService`, `NotificationService`, …)
  reçoit `ICurrentUserContext`, **filtre ses requêtes** (`Where(p => allowed.Contains(p.PrimaryPosition))`) et lève
  `UnauthorizedAccessException` pour toute opération refusée. L'interface affiche alors un message clair.
- Les `ViewModel` n'affichent un menu que si `Can(...)` ; mais la sécurité réelle est dans les services.
- **Tests obligatoires** (xUnit) : un joueur ne peut jamais lire un autre joueur ; un entraîneur des gardiens ne voit
  aucun attaquant ; un médecin ne reçoit aucun montant de contrat ; le préparateur physique ne peut pas modifier un
  diagnostic ; un `Player` ne reçoit pas de nom réel dans les comparables (§9.3).
- Journal d'audit : table `AuditLog` (UserId, Action, EntityType, EntityId, At) pour connexion, création/modification
  de joueur, export PDF, publication sociale, changement de rôle.

### 3.5 Gestion des utilisateurs et comptes de démonstration

- Écran **Utilisateurs** (Admin) : liste, création, modification du rôle, lien avec un joueur (rôle `Player`),
  activation/désactivation, réinitialisation du mot de passe, journal de connexion.
- Politique : mot de passe ≥ 8 caractères (BCrypt conservé), `MustChangePassword` à la première connexion pour les
  comptes créés par l'admin, verrouillage temporaire après 5 échecs.
- **Seed idempotent** : l'actuel `SeedData` ne s'exécute que si `Users` est vide. Ajouter
  `SeedData.EnsureRolesAsync` qui crée chaque compte manquant (vérification par `Username`), sans toucher aux joueurs.
  Comptes de démonstration (mots de passe d'exemple, à documenter dans le README uniquement) :

| Identifiant | Rôle | Mot de passe |
|---|---|---|
| admin | Admin | Vision2026! (existant) |
| president | President | President2026! |
| vp | VicePresident | Vice2026! |
| coach | HeadCoach | Coach2026! |
| coach.gardiens | GoalkeeperCoach | Gardiens2026! |
| coach.defense | DefenderCoach | Defense2026! |
| coach.milieu | MidfieldCoach | Milieu2026! |
| coach.attaque | AttackerCoach | Attaque2026! |
| prepa | FitnessCoach | Prepa2026! |
| medecin | Doctor | Medecin2026! |
| scout | Scout | Scout2026! (existant) |
| analyste | Analyst | Analyste2026! |
| joueur.xxx (3 comptes liés à 3 joueurs du seed) | Player | Joueur2026! |

### 3.6 Tableau de bord par rôle

Le shell (menu, cloche) s'adapte. Chaque rôle a **son** `DashboardViewModel` (ou un dashboard composé de cartes
filtrées par permission) :

- **Admin / HeadCoach** : vue actuelle + alertes club + agenda des séances/matchs.
- **President / VP** : KPI club (valeur de l'effectif, contrats à renouveler, talents, blessures, budget), rapports.
- **Coach de poste** : joueurs de son secteur, points à améliorer (attributs les plus faibles du secteur), progression
  sur 30 jours, prochaines séances, onze proposé pour son secteur.
- **FitnessCoach** : condition physique (Pace, Stamina, Strength, Agility, Jumping), charge récente (minutes jouées),
  joueurs à risque, bouton « Envoyer la séance » (notification), conseils de l'assistant IA (§10).
- **Doctor** : blessures actives, retours prévus, risque par joueur, récidives, disponibilité de l'effectif.
- **Scout** : cibles, shortlists, classement détection, vidéos à analyser.
- **Analyst** : file d'analyses vidéo, marqueurs, comparaisons.
- **Player** : portail personnel (§9).

---

## 4. Modèle de données — ajouts (migration `AddV2Modules`)

Toutes les entités ont `Id (Guid)`. Dates en UTC pour `CreatedAt`. Enums stockées en texte (comme l'existant).

| Entité | Champs principaux |
|---|---|
| `Notification` | RecipientId, Type, Title, Body, CreatedAt, ReadAt?, Priority, TargetKind, TargetId?, DedupKey (unique par destinataire) |
| `NotificationDelivery` | NotificationId, Channel (InApp/Telegram/Email), Status, SentAt?, Error? |
| `VideoClip` | PlayerId, Title, FilePath, ThumbnailPath?, DurationSec, RecordedAt, Source (Import/Recording/Cut), UploadedById, ConsentConfirmed, ParentClipId? |
| `VideoMarker` | ClipId, TimeSec, Type (Dribble/Pass/Shot/Defense/Goal/Mistake/Note), Note?, CreatedById |
| `VideoAnalysis` | ClipId, GeneratedAt, Model, Status, Summary, RawJson, FramesCount, ErrorMessage? |
| `SocialPost` | PlayerId, ClipId?, Platform, Caption, Status (Draft/Queued/Published/Failed), ExternalUrl?, PublishedAt?, CreatedById |
| `Lineup` | Name, FormationCode ("4-3-3"), Opponent?, MatchDate?, Notes?, IsPublished, CreatedById |
| `LineupSlot` | LineupId, SlotIndex, PositionKind, PlayerId?, X, Y, IsStarter, Instruction? |
| `Strategy` | Title, Content, MatchDate?, LineupId?, Visibility (Staff/Squad), CreatedById, PublishedAt? |
| `TrainingSession` | Date, Type (Tactical/Physical/Technical/Recovery), Title, Details, CoachId, TargetPositions |
| `Poll` | PlayerId?, Question, CreatedById, ClosesAt?, VisibleToPlayer |
| `PollOption` / `PollVote` | PollId, Label / OptionId, VoterId, At |
| `PlayerSnapshot` | PlayerId, Date (jour), CurrentAbility, Potential, Performance?, TalentScore, Confidence, InjuryRisk |
| `AppSetting` | Key, Value (par ex. `Tts.Enabled`, `Ai.Model`) — les secrets ne vont jamais ici (§11) |

`PlayerSnapshot` alimente l'évolution du joueur : réutiliser `TalentReport` si possible, sinon créer cette table
légère. Un snapshot par jour au maximum, créé après chaque évaluation/match, et **seed historique** (un point par
semaine sur 12 mois, calculé avec `ScoringInputBuilder.Build(player, asOf)` qui existe déjà).

---

## 5. Rappel : base de données

La base est **SQLite** (fichier `%LocalAppData%\Vision\vision.db`) via Entity Framework Core. Pour l'inspecter :
DB Browser for SQLite (`sqlitebrowser.org`) ou l'extension VS Code « SQLite Viewer ». **Fermer l'application ou ouvrir
en lecture seule** pour éviter les verrous. Les vidéos ne sont **pas** stockées dans la base : seulement leur chemin
(dossier `%LocalAppData%\Vision\media\videos\<playerId>\`).

---

## 6. Centre de notifications (PHASE 14 — [MUST])

### 6.1 La cloche aujourd'hui

Le badge affiche un nombre (6) mais **cliquer ne fait rien**. À corriger.

### 6.2 Comportement attendu

- Clic sur la cloche → **panneau latéral** (tiroir de 380 px, ouverture animée, fermeture au clic extérieur ou `Échap`).
- En-tête : titre « Notifications », compteur de non lues, boutons « Tout marquer comme lu » et filtres
  (Toutes / Non lues / Alertes / Séances / Tactique / Vidéos).
- Groupes : Aujourd'hui, Hier, Plus ancien. Chaque ligne : icône par type + couleur de priorité, titre, résumé,
  heure relative (« il y a 2 h »), point bleu si non lue, clic = marque comme lue **et navigue** vers l'objet
  (fiche joueur, contrat, blessure, onglet vidéo, tactique).
- Le badge de la cloche compte les **non lues** (et plus le nombre d'alertes du dashboard). Si 0, pas de badge.
- État vide soigné (« Vous êtes à jour »).

### 6.3 Génération et envoi

- `INotificationService` (Application) : `CreateAsync`, `GetForUserAsync(filter)`, `MarkReadAsync`, `MarkAllReadAsync`,
  `SendToPlayersAsync(playerIds, title, body, type)`.
- `NotificationGenerator` (service d'arrière-plan léger, exécuté à la connexion puis toutes les 15 min) crée les
  alertes automatiques : contrat expirant < 6 mois, retour de blessure prévu < 7 jours, confiance faible, nouvelle
  évaluation, analyse vidéo terminée, séance du lendemain, onze publié, sondage ouvert. `DedupKey` évite les doublons.
- **Envoi aux joueurs sur téléphone — limite à assumer** : une application de bureau WPF ne peut pas pousser une
  notification sur un téléphone. Implémenter une abstraction `INotificationChannel` avec :
  1. `InAppChannel` (portail joueur, §9) — toujours actif ;
  2. `TelegramChannel` [SHOULD] : l'admin enregistre un bot (token via secrets §11) ; le joueur lie son compte avec
     un code envoyé au bot (`/start CODE`) ; envoi par `https://api.telegram.org/bot<TOKEN>/sendMessage` (HTTP simple) ;
  3. `EmailChannel` [COULD] : SMTP configurable ;
  4. Évolution future (à documenter seulement) : application mobile ou PWA avec petit serveur ASP.NET Core et Web Push/FCM.
- Écran « Envoyer une notification » (HeadCoach, coachs de poste, préparateur physique, médecin selon permissions) :
  destinataires (joueur, groupe de postes, tout l'effectif), titre, message, pièce liée (séance, onze, vidéo),
  canaux, aperçu, historique d'envoi avec statut (envoyé, lu, échec).

---

## 7. Jauges, justification et rapport (PHASE 15 — [MUST])

### 7.1 Problème actuel

La justification est un **bloc de texte unique** séparé par « · », petit, dense, avec une police de 11–12 px
(fiche joueur et Rapports). Les chiffres ne ressortent pas.

### 7.2 Refonte : composant `JustificationPanel`

Étendre `JustificationItem` (sans casser les tests) avec des champs structurés optionnels :
`Section` (Summary/Strengths/Weaknesses/Potential/Style/Warnings/Conclusion), `Title`, `Value`, `Delta`, `Detail`.
`Text` reste généré (utilisé par le PDF et la lecture vocale). Le panneau occupe **toute la largeur disponible et
toute la hauteur nécessaire** (pas de zone qui coupe le texte, défilement de page uniquement).

Mise en page par sections, en cartes séparées :

1. **Résumé** : très grand score (`36–48 px`, gras, couleur selon le tableau BUG-03) + trois mini-chiffres
   Niveau / Potentiel / Performance (`24 px`, chiffres tabulaires) + phrase d'interprétation.
2. **Points forts** (vert) : une carte par attribut — nom, valeur en gros (`28 px`), pastille de delta
   « +17 vs moyenne des ailiers », **barre comparative** joueur vs moyenne du poste.
3. **Points faibles** (orange) : même présentation.
4. **Âge et potentiel** : marge de progression, tendance (mini-courbe `TrendChart` des évaluations), flèche ↑/↓/→.
5. **Style de jeu** : badge + 2 attributs déterminants.
6. **Alertes** (confiance faible, risque de blessure, blessure active) : cartes à bordure colorée avec icône.
7. **Conclusion** : encadré de recommandation (badge + règle déclenchée en une phrase lisible).

Typographie : corps 14 px, titres de section 16–18 px semi-gras, interligne 1,5, nombres en `Inter` avec chiffres
tabulaires si disponible. Couleurs sémantiques uniquement (vert positif, orange attention, rouge risque, bleu
information, gris neutre). Chaque ligne a une icône (✔/⚠/ℹ) en plus de la couleur.

### 7.3 Écran Rapports

Sélection du joueur → aperçu **en pleine largeur** (radar à droite, `JustificationPanel` à gauche, statistiques en
dessous). Boutons : « Exporter en PDF » (le PDF reprend les sections structurées, pas un paragraphe), « Exporter en CSV »,
**« Écouter le rapport »** (§7.4). Après export : fenêtre sombre avec « Ouvrir le fichier » / « Ouvrir le dossier ».

### 7.4 Assistant vocal (lecture à voix haute) — au choix de l'utilisateur

- Service `ISpeechService` (Desktop) : `SpeakAsync(IEnumerable<SpeechSegment>)`, `Pause`, `Resume`, `Stop`,
  `IsSpeaking`, `AvailableVoices`. Implémentation `System.Speech.Synthesis.SpeechSynthesizer` (NuGet `System.Speech`,
  Windows uniquement). Choisir une voix `fr-FR` ; si aucune n'est installée, afficher
  « Aucune voix française installée — Paramètres Windows > Heure et langue > Voix » (pas de plantage).
- Interface : bouton **« Écouter »** avec lecture / pause / arrêt, curseur de vitesse, choix de la voix,
  **surlignage de la section en cours**. L'utilisateur décide : un réglage « Lecture vocale » (activée/désactivée,
  mémorisé dans `AppSetting`) ; aucune lecture automatique sans clic, sauf si l'utilisateur l'active explicitement.
- `SpokenTextBuilder` (Application, **testé**) transforme les sections en phrases naturelles :
  « Score global quatre-vingt-sept sur cent. Niveau quatre-vingt-six, potentiel quatre-vingt-six… » (nombres
  écrits en lettres ou laissés au moteur de voix selon qualité ; éviter les symboles `/`, `+`, `·`).
- Disponible sur : fiche joueur (justification), Rapports, résumé de séance, analyse vidéo (§10).

---

## 8. Portail joueur, progression, sondages, comparables (PHASE 16 — [SHOULD])

Un joueur se connecte avec **son** compte (`Role = Player`, `PlayerId` renseigné). Il ne voit que ses données.

### 8.1 Écrans du portail (menu réduit)

- **Mon évolution** : sélecteur de période (7 jours / 30 jours / saison), cartes de variation (« Niveau +2,4 vs semaine
  dernière »), courbe `TrendChart`, et un **calendrier d'activité façon GitHub** (`ActivityHeatmap`, contrôle dessiné
  dans `OnRender` : colonnes = semaines, lignes = jours, 5 niveaux de vert ; l'intensité d'un jour = matchs +
  évaluations + séances + variation de score ; infobulle au survol « 12 mars : 1 match, +1,2 niveau »).
- **Mon profil** : anneaux, radar, points forts/faibles (le `JustificationPanel`, version joueur, sans données médicales
  détaillées ni commentaires internes des recruteurs).
- **Mes matchs**, **Mes évaluations** (résultats et axes de progression, pas les notes confidentielles),
  **Mes objectifs** (il peut mettre à jour sa progression), **Mes vidéos** (clips et analyses publiés pour lui).
- **Mes séances et stratégie** : prochaines séances, onze publié, consignes personnelles.
- **Notifications** (même centre que §6, filtré).
- **Mes sondages** : résultats des sondages marqués `VisibleToPlayer`.

### 8.2 Sondages

Les sondages sont des **votes du staff** sur un joueur (ex. « Faut-il le titulariser ? », « Niveau du dernier match »).
Création par coach/analyste/scout, vote nominatif ou anonyme, clôture, résultats en barres + consensus. Le joueur ne
voit que les sondages publiés pour lui. (Hypothèse à confirmer : voir §14.)

### 8.3 « Avec qui on le compare » — comparables

Service `SimilarPlayersService` (Application, **testé**) : distance euclidienne pondérée entre vecteurs d'attributs
(`AttributeProfile`), même poste, ± 3 ans, retourne les 3 profils les plus proches avec un pourcentage de similarité.
- Pour le staff : noms réels, radar superposé.
- Pour un **joueur** : les autres sont **anonymisés** (« Profil A — milieu offensif, 19–21 ans ») ; aucune donnée
  personnelle d'un autre joueur (nom, club, contrat, santé).
- Limite assumée : « comparaison sur les réseaux » ne peut pas interroger des données publiques externes sans API
  autorisée ; la comparaison porte sur la base interne, avec saisie manuelle possible de joueurs de référence.

### 8.4 Comparaison automatique et anonyme avec les joueurs du même profil (benchmark)

Objectif : dire à un joueur **où il se situe** par rapport aux joueurs comparables, sans jamais révéler d'identité.
Exemples de phrases produites : « Parmi les milieux offensifs de 18 à 20 ans (échantillon de 14 joueurs), ton niveau
actuel est dans les 25 % meilleurs. Ta progression sur 3 mois est au-dessus de la moyenne. Ta précision de passes est
sous la moyenne. »

- Service `PeerBenchmarkService` (Application, **C# pur, déterministe, testé**). Entrée : un joueur + critères de
  cohorte (même **poste**, **âge ± 1 an**, **taille ± 5 cm**, pied optionnel). Sortie `BenchmarkResult` :
  taille de l'échantillon, critères réellement utilisés, et pour chaque indicateur (niveau, potentiel, performance,
  score de talent, progression sur 3 mois, 8 axes du radar, buts et passes décisives par 90 min, précision de passes) :
  valeur du joueur, **moyenne de la cohorte**, **percentile** (0–100) et libellé « au-dessus / dans la moyenne / en dessous ».
- **Anonymat (k-anonymat)** : la cohorte doit compter **au moins 5 joueurs** (réglage `Benchmark.MinCohort`). Sinon le service
  **élargit automatiquement** les critères par étapes (taille → âge ± 2 → âge ± 3 → poste seul) et le **dit
  clairement** (« échantillon élargi à ± 3 ans »). Sous 5 joueurs même élargi : aucun benchmark, message
  « échantillon insuffisant ». Le joueur ne reçoit **jamais** de noms, clubs, dates de naissance ou valeurs individuelles
  d'un autre joueur, seulement des agrégats (moyenne, percentile, quartiles).
- Pour le **staff** : mêmes agrégats, avec en plus la liste nominative de la cohorte (permission `ViewPlayersByLine`).
- **Rôle de l'IA** : les chiffres sont calculés par le C#, jamais par l'IA. L'IA (si une clé est configurée) ne fait que
  **reformuler** le `BenchmarkResult` en phrases motivantes et conseils de progression ; sans clé, un **gabarit de phrases
  déterministe** produit le même texte de base. Ne jamais envoyer de nom dans le prompt (poste, tranche d'âge, indicateurs seulement).
- **Données de démonstration** : le seed actuel n'a que 5 joueurs par poste (40 au total), donc des cohortes trop petites.
  Passer le seed à **environ 120–160 joueurs** (même générateur déterministe `Random(42)`, mêmes garanties de démo conservées)
  pour obtenir des benchmarks crédibles ; le seed reste idempotent.
- Affichage : carte « Mes comparaisons » dans le portail joueur (percentiles en barres avec repère « moyenne »,
  flèches ↑/↓, textes lisibles), onglet « Benchmark » sur la fiche joueur pour le staff, lecture vocale possible (§7.4).
- Tests : cohorte correcte, percentiles sur jeux de données connus, élargissement progressif, refus sous le minimum,
  absence de toute donnée identifiante dans le résultat destiné à un joueur.

---

## 9. Tactique : formations, onze, stratégies (PHASE 17 — [SHOULD])

### 9.1 Écran « Tactique »

- Terrain dessiné (Canvas, vue de dessus, thème sombre, lignes claires). Bibliothèque de formations : `4-3-3`,
  `4-4-2`, `4-2-3-1`, `3-5-2`, `5-3-2`, `4-1-4-1` (coordonnées X/Y normalisées 0–1 par poste).
- Panneau des joueurs disponibles (filtre par poste, **exclut les blessés actifs** et signale les suspendus/fatigués),
  **glisser-déposer** d'un joueur sur un poste, remplaçants (7 à 9 places), capitaine, instructions par poste.
- **Proposition automatique du onze** (`LineupSuggester`, Application, **testé**, déterministe) :
  pour chaque poste de la formation, choisir le meilleur `TalentScore` parmi les joueurs disponibles du poste
  (ou du poste secondaire avec malus), en excluant les blessures actives et en pénalisant le risque élevé ;
  affecter sans doublon (algorithme glouton puis amélioration par échanges, ou hongrois). Afficher pour chaque
  choix la justification (« meilleur niveau du poste : 86, disponible »).
- Plusieurs onze nommés par match/adversaire, duplication, comparaison de deux onze (score moyen par ligne :
  défense / milieu / attaque).
- **Stratégies** : notes riches par match (plan de jeu, pressing, coups de pied arrêtés, consignes), pièces jointes
  (image du terrain, clip vidéo), visibilité « Staff » ou « Effectif ».
- **Publication** : « Publier à l'équipe » envoie une notification aux joueurs concernés (leur poste, leur consigne,
  l'heure du match) via §6 ; le joueur voit le onze publié dans son portail. Export du onze en image PNG et PDF.
- Séances d'entraînement : création par coach / préparateur physique (type, objectif, détails, postes concernés),
  notification automatique la veille.

---

## 10. Vidéos et analyse par IA (PHASES 18 et 19 — [MUST])

### 10.1 Cadrage honnête (à afficher aussi dans l'application, écran « À propos »)

L'analyse automatique image par image (suivi du ballon, détection exacte d'une passe) demande un modèle de vision
entraîné spécifiquement. **Approche retenue** : (1) le staff **pose des marqueurs** horodatés (dribble, passe, tir,
action défensive, erreur) → statistiques fiables ; (2) l'IA multimodale reçoit des **images extraites de la vidéo**
et produit une **analyse qualitative** (technique de dribble, qualité des passes, placement, points à travailler).
Le rapport IA est présenté comme **« analyse indicative à valider par le staff »**, jamais comme une mesure exacte.

### 10.2 Phase 18 — Module vidéo

- Écran **Vidéos** (menu) + onglet « Vidéos » sur la fiche joueur. Permissions du §3.
- **Importer** une vidéo (MP4/MOV/AVI) tournée avec un téléphone : copie dans le dossier média, génération d'une
  miniature et lecture de la durée avec **FFmpeg** (exécutable livré dans `tools/ffmpeg/` ou chemin configurable ;
  message d'aide si absent). Case obligatoire « Consentement obtenu » (joueur ou tuteur légal pour un mineur).
- **Enregistrer** [COULD] depuis une webcam/caméra USB avec `OpenCvSharp4` (`VideoCapture` → `VideoWriter`) : aperçu,
  bouton Enregistrer/Arrêter, enregistrement dans le même dossier média. Repli : message invitant à importer.
- **Lecteur** : `MediaElement` (H.264/AAC) ou `LibVLCSharp.WPF` pour une meilleure compatibilité des codecs ;
  lecture/pause, vitesse 0,25×–2×, saut image par image, barre de temps avec **marqueurs colorés**.
- **Marqueurs** : touches rapides (D = dribble, P = passe, T = tir, X = défense, E = erreur, G = but), note libre.
  Statistiques dérivées : nombre d'actions par type, ratio positif/négatif, chronologie.
- **Découpe de clip** : sélection début/fin → `ffmpeg -ss -to -c copy` (ou ré-encodage) → nouveau `VideoClip`
  (`ParentClipId`). Bouton « Marquer comme meilleur moment ».
- **Comparaison** de deux clips côte à côte (lecture synchronisée optionnelle).
- Stockage : chemins en base, fichiers dans `%LocalAppData%\Vision\media\`. Tests : service de métadonnées,
  validation du consentement, statistiques de marqueurs.

### 10.3 Phase 19 — Analyse IA

- `IVideoAnalysisService` (Application) / implémentation Infrastructure :
  1. **Extraction d'images** avec FFmpeg : 1 image toutes les N secondes (N configurable, défaut 3–5 s) **ou** autour des
     marqueurs (± 1 s), redimensionnées à 1024 px de large max, JPEG qualité 80. **Limiter à 20 images par requête**
     (découper en lots puis fusionner) pour maîtriser coût et latence.
  2. **Appel de l'API** (`HttpClient` vers `https://api.anthropic.com/v1/messages`, en-têtes `x-api-key` et
     `anthropic-version: 2023-06-01`) avec des blocs `image` en base64 (`media_type: image/jpeg`) suivis d'un bloc texte.
     Le **nom du modèle est configurable** (réglage `Ai.Model`, valeur par défaut un modèle Claude récent ; vérifier
     la liste dans la documentation Anthropic avant de figer). Timeout, relance limitée, annulation, barre de progression.
  3. **Prompt système** (français) : rôle d'analyste vidéo football, poste du joueur, consignes de prudence
     (« décris ce qui est visible, indique le niveau de certitude, n'invente aucune statistique »), et
     **réponse en JSON strict** :
     `{ "summary": "...", "dribbling": {"observations":[...],"score":0-100,"confidence":0-1},`
     `"passing": {...}, "positioning": {...}, "defending": {...}, "strengths":[...], "improvements":[...],`
     `"keyMoments":[{"timeSec":0,"description":"..."}], "caveats":[...] }`.
  4. **Validation** : parser avec `System.Text.Json`, rejeter/relancer si le JSON est invalide, borner les scores 0–100,
     enregistrer `VideoAnalysis.RawJson` + `Summary`. **Tests** du parseur avec des réponses valides, tronquées, hors-format.
- Résultats dans l'interface : cartes par compétence (anneau de score + observations), moments clés **cliquables**
  (le lecteur saute à `timeSec`), points forts/à travailler, bouton « Écouter l'analyse » (§7.4), export dans le PDF.
- Les scores de l'IA peuvent **alimenter une évaluation de type `Video`** (`EvaluationContext.Video`) seulement après
  validation manuelle par le staff (case « Appliquer à l'évaluation »). Jamais d'écriture automatique dans le scoring.
- **Confidentialité** : avant le premier envoi, afficher un avis clair (« des images de la vidéo seront envoyées à un
  service d'IA tiers »), exiger le consentement enregistré, **désactivable** dans les paramètres ; mode hors ligne =
  seule l'analyse par marqueurs reste disponible. Ne jamais envoyer de données personnelles (nom, club) dans le prompt :
  utiliser poste et âge.

### 10.4 Assistant IA par rôle (conseils)

`IAssistantService` : même client, avec des **prompts système par rôle** et un contexte limité aux données que ce rôle
a le droit de voir (§3) :
- Préparateur physique : conseils de travail physique à partir des attributs, charge et blessures ; propose un plan de
  séance, qu'il peut envoyer en notification après relecture.
- Médecin : synthèse de risque, points de vigilance (rappel : aide à la décision, pas un avis médical).
- Coach de poste : axes d'amélioration du secteur, exercices suggérés.
- Président : synthèse exécutive de l'effectif.
Toujours : bandeau « Suggestion générée par IA — à valider », bouton Écouter, historique, aucune action automatique.

---

## 11. Promotion du joueur et publication (PHASE 20 — [MUST] pack + YouTube)

### 11.1 Le bouton « Promouvoir le joueur »

Sur la fiche joueur et sur chaque clip : assistant en 4 étapes — (1) **choix des clips** (l'IA propose les meilleurs
moments à partir des marqueurs et de l'analyse, l'utilisateur coche), (2) **légende** générée par l'IA (modifiable,
ton sobre, hashtags, **sans données sensibles** : pas d'adresse, pas de santé, pas de contrat), (3) **plateformes**,
(4) **aperçu et confirmation** (rien n'est publié sans clic final et sans consentement enregistré ; refus automatique
pour un mineur sans consentement du tuteur). Chaque publication est tracée dans `SocialPost` et `AuditLog`.

### 11.2 Canaux (ordre d'implémentation, avec contraintes réelles)

1. **Pack de promotion** [MUST, fonctionne toujours] : génère un dossier prêt à publier — clip(s) MP4, miniature,
   carte joueur en image (nom, poste, âge, scores), légende, hashtags — copie la légende dans le presse-papiers et ouvre
   la page d'envoi de la plateforme choisie dans le navigateur. Aucun compte développeur requis.
2. **Vitrine HTML du joueur** [SHOULD] : page statique autonome (profil, radar, clips, statistiques publiables)
   exportée en dossier, hébergeable gratuitement (GitHub Pages, Netlify). C'est la version « réseau » réaliste sans
   serveur : un lien à envoyer à des recruteurs ou clubs.
3. **YouTube** [MUST pour la démo] : API YouTube Data v3 (`videos.insert`, NuGet `Google.Apis.YouTube.v3`),
   OAuth 2.0 « application de bureau » avec redirection locale. **À savoir** : les projets API non audités sont
   limités (vidéos publiées en **privé** tant que l'audit n'est pas fait) et le quota d'envoi est coûteux — vérifier
   les limites actuelles dans la documentation. Pour la démonstration : envoi en « non répertoriée » ou « privée » avec
   un compte de test, et message explicite sur cette limite.
4. **Facebook (Page)** [COULD] : Graph API, envoi de vidéo sur une **Page** avec jeton de Page. Nécessite une app
   Meta ; en mode développement, seuls les comptes ayant un rôle sur l'app peuvent publier ; la mise en production demande
   une revue Meta. Publier sur un profil personnel n'est pas possible via l'API.
5. **Instagram / TikTok / WhatsApp** [COULD] : Instagram (Reels) via Graph API exige un compte professionnel lié à une
   Page et une vidéo accessible par URL publique ; TikTok demande une validation d'application ; WhatsApp : simple lien
   de partage `wa.me` avec le texte. Si non implémentés : afficher « Non connecté » et proposer le pack (canal 1).
- Architecture : `ISocialPublisher` (une implémentation par plateforme), `SocialPublishService` (file, statut, réessai),
  écran **Publications** (brouillons, publiés, échecs, lien externe). **Jetons OAuth** chiffrés (§12).
- Un « vrai réseau Vision » entre clubs nécessiterait un serveur central (ASP.NET Core + base partagée +
  comptes + modération). **Hors périmètre de cette itération** : le documenter dans la feuille de route (V3).

---

## 12. Sécurité, confidentialité, secrets

- **Secrets** (clé d'API IA, token Telegram, jetons OAuth) : saisis dans Paramètres > Intégrations, **chiffrés avec
  DPAPI** (`System.Security.Cryptography.ProtectedData`, portée `CurrentUser`) et stockés dans un fichier hors dépôt
  (`%LocalAppData%\Vision\secrets.bin`). `.gitignore` : `secrets*`, `*.local.json`, `media/`, `*.db`. Bouton « Tester la connexion ».
- **Mineurs** : champ `IsMinor` calculé ; consentement parental obligatoire avant publication ou envoi à un service
  d'IA ; mention dans le README (vérifier le cadre légal local sur la protection des données personnelles).
- **Journal d'audit** (§3.4) ; durée de conservation des vidéos configurable ; suppression d'un clip = suppression du
  fichier et des analyses associées.
- **Mots de passe** : BCrypt (existant) ; jamais journalisés ; verrouillage après échecs.
- **Hors ligne** : l'application reste utilisable sans internet ; seules l'IA, Telegram et la publication demandent une connexion,
  avec message clair si elle est absente.

---

## 13. Plan d'exécution (une phase à la fois)

Chaque phase : build OK, tests OK, commit `dev`, `PROGRESS.md` mis à jour, captures dans `docs/screens/phaseXX/`.

| Phase | Contenu | Validation |
|---|---|---|
| 12 | Correctifs §1 : `Option.ToString`, styles implicites, `DateField`, dialogues sombres, barre de titre sombre, couleurs sémantiques, comparateur, états vides | Captures de tous les écrans sans défaut |
| 13 | **Pré-requis** : `Option.ToString` (BUG-01) pour que les listes de rôles s'affichent. Puis rôles, hiérarchie du `HeadCoach` (sur-ensemble des autres coachs), `ICurrentUserContext`, `IPermissionService`, filtrage par service, écran Utilisateurs, comptes de démo, `AuditLog`, tableaux de bord par rôle (13a domaine+tests, 13b services+migration+seed, 13c interface) | Tests de permissions verts ; connexion avec chaque rôle |
| 14 | `Notification`, panneau cloche, générateur, envoi, canal Telegram (SHOULD), écran d'envoi | Clic cloche ouvre le centre ; marquer lu ; navigation depuis une notification |
| 15 | `JustificationPanel`, Rapports refondus, PDF structuré, `ISpeechService`, `SpokenTextBuilder` | Lecture vocale fr-FR ; rapport lisible plein écran |
| 16 | Portail joueur, `PlayerSnapshot` + seed historique, `ActivityHeatmap`, sondages, comparables anonymisés, **benchmark anonyme (§8.4)**, seed élargi à ~120–160 joueurs | Compte joueur isolé (test) ; heatmap fonctionnelle |
| 17 | Terrain, formations, glisser-déposer, `LineupSuggester`, stratégies, séances, publication aux joueurs | Onze proposé cohérent (tests) ; notification reçue |
| 18 | Module vidéo : import, FFmpeg, lecteur, marqueurs, découpe, consentement | Import → lecture → marqueurs → clip |
| 19 | Analyse IA (images + JSON), résultats cliquables, assistant par rôle, paramètres IA | Analyse réelle d'un clip avec clé de test ; repli propre sans clé |
| 20 | Assistant « Promouvoir », pack de promotion, vitrine HTML, YouTube, Publications | Pack généré ; envoi YouTube en privé/non répertorié |
| 21 | Finitions : performance, états vides, accessibilité, README, `docs/`, feuille de route V3, script de démo | Démo complète sans erreur sur machine propre |

### Paquets NuGet prévus (à vérifier avant ajout)

`System.Speech`, `Google.Apis.YouTube.v3`, `Google.Apis.Auth`, `OpenCvSharp4` + `OpenCvSharp4.runtime.win` +
`OpenCvSharp4.WpfExtensions` (COULD), `LibVLCSharp.WPF` + `VideoLAN.LibVLC.Windows` (optionnel), `QuestPDF` et
`CsvHelper` (déjà présents). Appels REST (IA, Telegram, Facebook) avec `HttpClient` + `System.Text.Json` : pas de SDK obligatoire.

---

## 14. Décisions prises avec l'étudiant et points restants

Décidé : le **HeadCoach voit tout** (§3.2) ; la date de présentation est repoussée (pas de contrainte immédiate) ;
les sondages sont des votes du staff **et** le benchmark anonyme (§8.4) donne au joueur sa position par rapport à son profil ;
la comparaison porte sur la base interne (pas de données externes).

Restant :
1. **Notifications téléphone** : Telegram (et/ou e-mail) comme canal de départ, application mobile en évolution ? (hypothèse retenue : oui)
2. **Clé d'API IA** : nécessaire pour l'analyse vidéo et les textes générés ; sans clé, mode marqueurs + gabarits déterministes.
3. **YouTube** : pas de clé pour l'instant. Une application « de bureau » se crée gratuitement dans Google Cloud Console
   (écran de consentement OAuth en mode test, ajouter son compte comme utilisateur test, activer YouTube Data API v3) ; en
   attendant, **le pack de promotion (§11.2, canal 1) est la voie par défaut** et YouTube reste un canal optionnel désactivé tant
   qu'aucun identifiant n'est configuré (message clair, aucun plantage).

---

## 15. À ajouter à `AGENT.md`

```
## Règles V2 (ajoutées)
9. Lire VISION_V2_SPEC.md en entier. Exécuter les phases 12 à 21 dans l'ordre, une seule à la fois, sans en sauter ni en fusionner.
10. Pré-requis visuel : le record Option<T> surcharge ToString() => Label (sinon les listes affichent "Option { Label = ... }").
    Aucun texte sombre sur fond sombre : tout contrôle utilisé a un style implicite du thème.
11. Rôles : 13 rôles (§3). Le HeadCoach est le chef : ses permissions sont un sur-ensemble de celles des coachs de poste,
    du préparateur physique, du scout et de l'analyste, plus la lecture médicale. Test obligatoire.
12. Les permissions sont appliquées dans les SERVICES (ICurrentUserContext + IPermissionService), jamais seulement en
    masquant des boutons. Un joueur ne voit que ses propres données.
13. Anonymat : benchmark et comparables destinés à un joueur = agrégats uniquement, jamais de nom, club ou date de naissance
    d'un autre joueur. Cohorte minimale de 5 joueurs, élargissement automatique annoncé à l'utilisateur.
14. Aucun secret dans le dépôt (DPAPI, %LocalAppData%). Aucune publication ni envoi à une IA sans consentement enregistré.
15. L'IA est une aide : réponses JSON validées, "analyse indicative", aucun calcul de score par l'IA, aucune écriture
    automatique dans le scoring. Les chiffres viennent toujours du C#.
16. Pas de MessageBox système : utiliser DialogService en thème sombre.
17. Une migration EF par phase (ex. AddRolesAndPermissions) ; seed idempotent, vérifié par compte/entité.
18. Après chaque phase : build OK, tests verts (les 41 existants + les nouveaux), commit sur dev, PROGRESS.md à jour,
    captures dans docs/screens/phaseXX/.
```

## 16. Message de lancement : PHASE 13 (rôles), étapes 13a et 13b

```
Tu es mon développeur C# senior. Lis AGENT.md, PROGRESS.md puis VISION_V2_SPEC.md en entier (surtout §1 BUG-01, §3, §4 et §12).
Le projet Vision (WPF .NET 10) est déjà fonctionnel : ne casse rien, ne renomme rien d'existant.

MISSION : PHASE 13, comptes, rôles et permissions. Fais 13a puis 13b, puis ARRETE-TOI et fais-moi un rapport.

Pré-requis (5 minutes) : dans le record Option<T>, ajoute `public override string ToString() => Label;` (BUG-01), pour que les
listes déroulantes affichent le libellé au lieu de "Option { Label = ... }".

13a, domaine et règles (Vision.Domain et Vision.Application, C# pur, sans accès base ni interface) :
- Étends UserRole (en gardant Admin et Scout) : President, VicePresident, HeadCoach, GoalkeeperCoach, DefenderCoach,
  MidfieldCoach, AttackerCoach, FitnessCoach, Doctor, Analyst, Player.
- Étends User : PlayerId?, Email?, Phone?, IsActive, MustChangePassword, LastLoginAt?, TelegramChatId?, FailedLoginCount, LockedUntil?.
- Crée enum Permission, IPermissionService (Can(role, permission), PermissionsFor(role), AllowedPositions(role)) et
  ICurrentUserContext (utilisateur courant, rôle, PlayerId, Can(permission), AllowedPositions). Applique la matrice du §3.3.
- RÈGLE DU CHEF : le HeadCoach voit et peut faire tout ce que font les coachs de poste, le préparateur physique, le scout et
  l'analyste, plus la LECTURE du volet médical ; AllowedPositions(HeadCoach) = toutes les positions. Il ne gère pas les
  utilisateurs et ne modifie pas un diagnostic. Écris le test qui le garantit pour chaque rôle concerné.
- Portées par poste : GoalkeeperCoach = gardiens ; DefenderCoach = défenseurs centraux et latéraux ; MidfieldCoach = les trois
  milieux ; AttackerCoach = ailiers et attaquants. Doctor = volet médical seulement, sans montants de contrat. Player = lui seul.
- Tests xUnit (en plus des 41 existants) : un joueur ne lit jamais un autre joueur ; l'entraîneur des gardiens ne voit aucun
  attaquant ; le médecin ne reçoit aucun montant de contrat ; le préparateur physique ne modifie pas un diagnostic ; le HeadCoach
  est un sur-ensemble de chaque coach de poste.

13b, infrastructure :
- Migration EF AddRolesAndPermissions (utilisateurs étendus + table AuditLog : UserId, Action, EntityType, EntityId, At).
- AuthService : verrouillage 15 minutes après 5 échecs, MustChangePassword, LastLoginAt, refus des comptes inactifs.
- SeedData.EnsureRolesAsync, IDEMPOTENT (vérifie chaque Username) : crée les comptes du §3.5 (admin, scout existants conservés) et 3 comptes
  Player liés à 3 joueurs du seed. Appelle-le au démarrage après EnsureSeedAsync.
- Branche ICurrentUserContext sur la session et applique le filtrage DANS les services : PlayerService, DashboardService,
  TalentDetectionService, ComparisonService, EvaluationService, MatchStatService, InjuryService, CareerService, ShortlistService,
  ReportService. Opération refusée = UnauthorizedAccessException ; liste filtrée = seulement les joueurs autorisés.
- AuditLog : connexion, création/modification de joueur, export PDF, changement de rôle.
- Tests d'intégration sur une base SQLite temporaire : un rôle Player ne récupère que son joueur ; le médecin ne reçoit aucun contrat.

Règles : code complet, chemins exacts, commentaires courts en français, build + dotnet test verts, un commit par étape sur dev
(feat(auth): ...), PROGRESS.md à jour. Si une limite approche, termine le fichier en cours et dis-moi où reprendre.
Quand 13a et 13b sont terminées : donne-moi la liste des fichiers créés ou modifiés, les commandes à lancer et ce que je dois
vérifier. Ne commence PAS la 13c (écran Utilisateurs, menus et tableaux de bord par rôle) avant mon accord.
```
