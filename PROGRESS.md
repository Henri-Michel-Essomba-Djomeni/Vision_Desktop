# PROGRESS.md
Dernière mise à jour : 06/12/2026
Phase en cours : 15b terminée (assistant vocal : SpokenTextBuilder, SpeechService System.Speech, surlignage des sections, réglage par utilisateur)
Prochaine action : attendre l'accord pour la phase 16
Erreurs connues : aucune (build OK, 176 tests verts) ; avertissements NU1701 liés aux packages OpenTK/SkiaSharp.Views.WPF inutilisés

- [x] Phase 0 - structure
- [x] Phase 1 - domaine et base
- [x] Phase 2 - moteur de scoring et tests (41 tests verts)
- [x] Phase 3 - theme et coquille
- [x] Phase 4 - tableau de bord
- [x] Phase 5 - joueurs et fiche (build valide sous Windows)
- [x] Phase 6 - evaluation et matchs (build OK, tests verts)
- [x] Phase 7 - detection de talents (build OK, 44 tests verts)
- [x] Phase 8 - comparateur (build OK, 48 tests verts)
- [x] Phase 9 - carriere, medical, shortlists (build OK, 51 tests verts)
- [x] Phase 10 - exports et parametres (build OK, 56 tests verts)
- [x] Phase 11 - finitions et livraison (ajout shortlist fiche/liste, ecran A propos, publish OK)
- [x] Phase 13a - domaine roles et permissions (Option.ToString, 13 roles, User etendu, Permission/IPermissionService/ICurrentUserContext, tests)
- [x] Phase 13b - infrastructure roles/permissions (migration AddRolesAndPermissions, AuthService lockout/MustChangePassword/LastLoginAt, SeedData.EnsureRolesAsync, filtrage services, AuditLog, tests integration)
- [x] Phase 13c - interface roles/utilisateurs (libelles roles, menu par permissions, ecran Utilisateurs admin, changement mot de passe obligatoire, tableaux de bord par role, tests)
- [x] Phase 12a - design system sombre (styles implicites, LinkButton, DateField fr-FR, dialogues sombres, titre DWM, Mappers semantiques uniques, barres de risque colorees, boutons de liste lisibles)
- [x] Phase 12b - correctifs par ecran (comparateur SelectedValue/auto/doublon + 3 tests, joueurs bouton unique et colonne Nom, slider talents, badges carriere et etat vide contrats, medical, virtualisation matchs, shortlists, sections rapports, sidebar, scripts/run.ps1, docs/ui-checklist.md) (87 tests verts)
- [x] Phase 12c - journal de plantage (handlers Dispatcher/AppDomain/TaskScheduler, demarrage protege, journal %LocalAppData%\Vision\logs\crash-AAAA-MM-JJ.log, dialogue sombre avec bouton Ouvrir le journal, + 6 tests du formateur) (93 tests verts)
- [x] Garde-fou migrations - migration SyncModelChanges + 2 tests (Model_has_no_pending_changes via HasPendingModelChanges, migrations completes sur base SQLite vide puis SeedData/EnsureRoles) + regle 20 dans AGENT.md (95 tests verts)
- [x] Phase 14a - centre de notifications (entites Notification/NotificationDelivery, enums, migration AddNotifications, INotificationService garde par ICurrentUserContext, portee par poste a l'envoi, NotificationGenerator login + 15 min avec DedupKey, panneau lateral 380 px avec filtres/groupes/etat vide, navigation et badge non lues en direct, remplacement d'IAlertService par le panneau) (101 tests verts)
- [x] Phase 14b-1 - envoi aux joueurs (SenderId/BatchId + migration AddNotificationSender, ecran Envoyer une notification avec destinataires limites a la portee du role, types Message/Seance/Consigne, priorite, titre 80 / message 500, apercu et avertissement des joueurs sans compte, historique par lot avec lus x/y et visibilite Admin/HeadCoach, ecran Utilisateurs avec creation en masse des comptes joueurs idempotente, mots de passe temporaires affiches une seule fois avec Copier/Export CSV, audit) (105 tests verts)
- [x] Phase 14b-2 - canal Telegram (ISecretStore + DpapiSecretStore chiffre CurrentUser dans %LocalAppData%\Vision\secrets.bin, jeton jamais journalise ni affiche, onglet Parametres > Integrations reserve aux admins avec PasswordBox + Tester/Supprimer, INotificationChannel InApp/Telegram avec NotificationDelivery Sent/Failed, client HTTP 10 s + une relance et erreurs nettoyees, liaison par code 6 caracteres valable 10 min avec getUpdates toutes les 3 s puis reponse Compte lie, Delier, boutons dans Mon espace et Utilisateurs, envoi multi-canaux avec avertissement des joueurs sans Telegram et succes de l'in-app meme si Telegram echoue, tests DPAPI/canal/codes/liaison) (130 tests verts)
- [x] Phase 15a - justification structuree et rapport (JustificationItem etendu en parametres optionnels Section/Title/Value/Delta/Detail/PeerValue sans casser les appels existants, JustificationBuilder remplit les champs avec ordre de sections stable et sortie deterministe, controle JustificationPanel reutilise partout : resume score 40 px + mini-chiffres 24 px, cartes points forts/faibles valeur 28 px avec pastille de delta et barres comparatives joueur vs moyenne du poste, age/potentiel avec fleche et mini-courbe TrendChart, style en badge, alertes a bordure coloree, conclusion recommandation, pleine largeur sans defilement interne, ecran Rapports en pleine largeur justification a gauche et radar a droite avec bouton Ecouter desactive (15b), PDF QuestPDF par sections colorees avec barres comparatives plus synthese en paragraphe unique separe par des points, tests sections/valeurs/determinisme et rendu PDF complet/sans match/sans evaluation/gardien) (138 tests verts)
- [x] Phase 15b - assistant vocal (NombreEnLettres 0 a 100 teste, SpokenTextBuilder pur et deterministe transformant les sections en phrases naturelles sans slash/plus/point milieu/tiret ni chiffres, segments par section, SpeechSession a etats testee avec faux service, ISpeechService Desktop sur System.Speech avec voix fr-FR, vitesse, Pause/Resume/Stop et evenement SegmentStarted, barre SpeechControls sur fiche joueur/Rapports/Mon espace avec Ecouter remplaçant l'emplacement desactive, surlignage accentue de la section lue dans JustificationPanel, reglage Lecture vocale par utilisateur dans AppSetting avec migration AddAppSettings, arret systematique sur changement d'ecran et fermeture, dialogue sombre si aucune voix francaise) (176 tests verts)
