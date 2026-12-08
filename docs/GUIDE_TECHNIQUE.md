# Guide technique — carte du code et recettes

## Architecture en 4 projets

```
Vision.Domain          Entités, enums, aucune dépendance (C# pur domaine)
Vision.Application     Logique pure et interfaces : Scoring, Benchmark,
                       Tactics (moteur), Speech, Video, Abstractions, Models
Vision.Infrastructure  EF Core/SQLite (Data), implémentations des services,
                       sécurité (DPAPI, BCrypt, garde-fous d'accès), clients IA/Telegram/YouTube
Vision.Desktop         WPF MVVM : Views (XAML), ViewModels, Controls dessinés
                       à la main (RadarChart, TrendChart, TacticsPitch…), DialogService sombre
Vision.Tests           xUnit (308+ tests) : moteur pur, services sur SQLite temporaire,
                       gardes statiques XAML, garde-fou de migrations
```

La règle d'or : **les permissions et la portée sont appliquées dans les services** (`Vision.Infrastructure/Security/AccessGuard.cs`), jamais seulement dans l'interface. Le bureau ne fait que refléter ce que les services acceptent.

## Où se trouve chaque calcul (fichiers exacts)

| Calcul | Fichier |
|---|---|
| Niveau actuel (CA) | `Vision.Application/Scoring/CurrentAbilityCalculator.cs` |
| Potentiel + tendance | `Vision.Application/Scoring/PotentialCalculator.cs` |
| Performance (10 derniers matchs ≥20 min, gardien) | `Vision.Application/Scoring/PerformanceCalculator.cs` |
| Risque de blessure | `Vision.Application/Scoring/InjuryRiskCalculator.cs` |
| Profil, recommandation, style | `Vision.Application/Scoring/ProfileClassifier.cs` |
| Assemblage du score + confiance | `Vision.Application/Scoring/ScoringEngine.cs` (`Compute`), détail : `Explain` dans le même fichier |
| Justification textuelle | `Vision.Application/Scoring/JustificationBuilder.cs` |
| Libellés français | `Vision.Application/Scoring/Labels.cs` |
| Benchmark anonyme (cohortes, percentiles) | `Vision.Application/Benchmark/PeerBenchmarkService.cs`, phrases : `BenchmarkTextBuilder.cs` |
| Formations | `Vision.Application/Tactics/FormationLibrary.cs` |
| Disponibilité tactique | `Vision.Application/Tactics/AvailabilityCalculator.cs` |
| Proposition du onze | `Vision.Application/Tactics/LineupSuggester.cs` |
| Validation / comparaison de compositions | `Vision.Application/Tactics/LineupValidator.cs`, `LineupComparer.cs` |
| Édition des postes (placer/échanger/retirer) | `Vision.Application/Tactics/LineupEditor.cs` |
| Statistiques vidéo depuis marqueurs | `Vision.Application/Video/` (`VideoStatsCalculator`) |
| Texte parlé + nombres en lettres | `Vision.Application/Speech/SpokenTextBuilder.cs`, `NombreEnLettres.cs` |

Les services qui chargent la population et appliquent la portée sont dans `Vision.Infrastructure/Services/` (`BenchmarkService`, `LineupService`, `TacticsService`, `PollService`, `ActivityService`, `DataBackupService`, `PlayerCsvImportService`, `NotificationGenerator` pour les alertes et le rappel de séance de la veille).

## Ajouter…

### Un poste (Position)
1. `Vision.Domain/Enums/Enums.cs` : ajouter la valeur à `Position` (en fin, pour ne pas décaler les index existants).
2. `Vision.Application/Scoring/Labels.cs` : libellé français.
3. `Vision.Application/Scoring/DefaultScoringConfig.cs` : poids par attribut pour le nouveau poste.
4. `Vision.Application/Scoring/RadarProfile.cs` : axes du radar (réutiliser ceux des joueurs de champ sauf gardien).
5. `Vision.Application/Tactics/FormationLibrary.cs` : le cas échéant dans les formations.
6. `Vision.Infrastructure/Security/PermissionService.cs` : rattacher le poste au secteur du coach concerné (`GoalkeeperPositions`, `DefenderPositions`…).
7. Migration EF (voir ci-dessous) car `Position` est stockée en texte — en pratique aucun changement de schéma n'est requis pour une simple valeur d'enum en texte, mais le snapshot doit rester synchronisé : lancez la commande de migration et vérifiez.

### Un attribut (AttributeKey)
1. `Enums.cs` : ajouter la valeur dans le bon groupe commenté.
2. `DefaultScoringConfig.cs` : poids pour chaque poste (0 accepté).
3. `RadarProfile.cs` : si l'attribut doit apparaître sur le radar des joueurs de champ/gardiens.
4. `ProfileClassifier.cs` : éventuellement dans les styles de jeu (`Styles`).
5. `MigrationGuardTests` doit rester vert (enum en texte : pas de migration de schéma, mais vérifiez).

### Un rôle (UserRole)
1. `Enums.cs` : ajouter la valeur à `UserRole`.
2. `PermissionService.cs` : permissions du rôle + portée (`AllowedPositions`) ; **HeadCoach doit rester un sur-ensemble** des rôles coachs/fitness/scout/analyste (test existant).
3. `Labels.cs` : `RoleLabel`.
4. `MenuProvider.cs` : écrans visibles pour ce rôle (optionnel).
5. `docs/ROLES_ET_PERMISSIONS.md` : régénérer le bloc marqué (le test échouera sinon).
6. Comptes de démonstration : `SeedData.EnsureRolesAsync` (+ incrémenter `SeedData.CurrentSeedVersion`).

### Une permission
1. `Vision.Application/Security/Permission.cs` : ajouter la valeur (en fin).
2. `PermissionService.cs` : l'accorder aux rôles concernés (Admin = toutes via `AllPermissions()`).
3. L'exiger dans le service : `AccessGuard.EnsurePermission(_user, Permission.X)`.
4. Régénérer `docs/ROLES_ET_PERMISSIONS.md`.

### Un écran
1. ViewModel dans `Vision.Desktop/ViewModels/` (hérite `ViewModelBase`, `Title` = titre de fenêtre ; vos champs de saisie portent des noms propres et démarrent vides).
2. Vue XAML dans `Vision.Desktop/Views/` + code-behind minimal (initialisation + branchements d'événements vers le ViewModel uniquement).
3. Déclarer la paire dans `App.xaml` (DataTemplate) et `App.xaml.cs` (`AddTransient`).
4. Menu : `MenuProvider.cs` (clé, libellé, icône, permission requise) + `MainViewModel` (`ShowX`, `Titles`, `Navigate`) + bouton dans `MainWindow.xaml` (et pile joueur si pertinent). Icônes : géométries dans `Vision.Desktop/Themes/Icons.xaml`.
5. Listes déroulantes : **jamais** `DisplayMemberPath` — le style global lit `Label`, `DisplayName`, `Name`, `FullName`, `Title` ou `Text` via `DisplayTextConverter`.
6. Règles 21–23 d'AGENT.md : champs vides, rien de neutre en rouge (orange pour les avertissements), aucun libellé tronqué sans infobulle/ellipse.

### Une migration EF
```powershell
dotnet ef migrations add NomDeLaMigration --project Vision.Infrastructure --startup-project Vision.Desktop --output-dir Data/Migrations
```
Toute modification du modèle (entité, relation, index, DbSet) exige la migration **dans le même commit** (règle 20). `MigrationGuardTests` vérifie l'absence de changements en attente et le démarrage complet sur base vide.

## Commandes courantes

```powershell
dotnet build Vision.slnx
dotnet test Vision.slnx
dotnet run --project Vision.Desktop          # application (Debug)
dotnet ef migrations add X --project Vision.Infrastructure --startup-project Vision.Desktop --output-dir Data/Migrations
powershell -File scripts\publish.ps1          # publication Release dans publish\
powershell -File scripts\build-installer.ps1  # publication + Inno Setup (Vision-Setup-1.0.0.exe)
```

## Secrets, IA, Telegram, YouTube

- **Secrets** : jamais en base ni dans les journaux. `ISecretStore`/`DpapiSecretStore` chiffre avec DPAPI (utilisateur courant) dans `%LocalAppData%\Vision\secrets.bin`. Clés : `ai.anthropic.apiKey`, `ai.gemini.apiKey`, `telegram.botToken`, `youtube.clientId`, `youtube.clientSecret`, `youtube.refreshToken`. Les sauvegardes `.visionbackup` ne contiennent **pas** les secrets.
- **IA** : `IAiClientFactory` choisit le fournisseur actif (`Ai.Provider`), avec repli optionnel vers l'autre fournisseur si son avis de confidentialité a été accepté. L'utilisateur actif pour la confidentialité est **par utilisateur** (`AppSetting`, clé par fournisseur). Aucune clé n'est jamais journalisée : les erreurs des clients repartent nettoyées (`AiApiException`). Le **mode démonstration** (`DemoAiClient`) ne produit que des textes fictifs étiquetés.
- **Telegram** : `TelegramChannel` envoie via le Bot API ; la liaison se fait par code à 6 caractères valable 10 minutes (`TelegramLinkService`, interrogation des mises à jour). L'échec Telegram n'empêche jamais la notification in-app.
- **YouTube** : OAuth bureau PKCE avec retour loopback `127.0.0.1` (portée `youtube.upload`), jeton de rafraîchissement stocké DPAPI, upload resumable Data API v3. Les apps non vérifiées restent limitées (vidéos privées) — l'avertissement est affiché dans l'assistant de promotion.

## Journaux

- `%LocalAppData%\Vision\logs\crash-AAAA-MM-JJ.log` : exceptions non gérées (interface, domaine, tâches) et erreurs d'arrière-plan journalisées au démarrage/connexion. Le dialogue de plantage propose d'ouvrir ce journal.
- **Audit** (table `AuditLog`, écran Utilisateurs pour l'Admin) : créations/suppressions sensibles — publication de composition, sauvegarde/restauration/réinitialisation, import CSV, envois de notifications, actions vidéo/promotion, connexions et verrouillages (`AuthService`).
