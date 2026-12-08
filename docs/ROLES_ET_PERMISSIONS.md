# Rôles et permissions

> Le tableau ci-dessous est **généré par un test** (`RolesPermissionsDocTests`) à partir de `PermissionService` : si vous modifiez la matrice des permissions, régénérez ce bloc (le test échouera tant que le fichier n'est pas à jour). Les règles sont d'abord vérifiées dans les services (Infrastructure), jamais seulement dans l'interface.

<!-- GENERATED:START -->
| Rôle | Portée postes | ManageUsers | ViewAllPlayers | CreateEvaluation | ViewMedical | EditMedical | ViewContractsFinance | ManageTactics | ViewPublishedLineup | UploadVideos | RunVideoAnalysis | PublishSocial | SendNotifications | EditScoringSettings | CreatePolls | Vote | EditPlayer |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Administrateur | Tous | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| Président | Tous | — | ✓ | — | ✓ | — | ✓ | — | ✓ | — | — | ✓ | ✓ | — | — | ✓ | — |
| Vice-président | Tous | — | ✓ | — | ✓ | — | ✓ | — | ✓ | — | — | ✓ | ✓ | — | — | ✓ | — |
| Entraîneur principal | Tous | — | ✓ | ✓ | ✓ | — | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | ✓ | ✓ | ✓ |
| Entraîneur des gardiens | Gardien | — | ✓ | ✓ | ✓ | — | — | ✓ | ✓ | ✓ | ✓ | — | ✓ | — | ✓ | ✓ | ✓ |
| Entraîneur des défenseurs | Défenseur central, Latéral | — | ✓ | ✓ | ✓ | — | — | ✓ | ✓ | ✓ | ✓ | — | ✓ | — | ✓ | ✓ | ✓ |
| Entraîneur du milieu | Milieu défensif, Milieu central, Milieu offensif | — | ✓ | ✓ | ✓ | — | — | ✓ | ✓ | ✓ | ✓ | — | ✓ | — | ✓ | ✓ | ✓ |
| Entraîneur des attaquants | Ailier, Attaquant | — | ✓ | ✓ | ✓ | — | — | ✓ | ✓ | ✓ | ✓ | — | ✓ | — | ✓ | ✓ | ✓ |
| Préparateur physique | Tous | — | ✓ | ✓ | ✓ | — | — | — | ✓ | — | — | — | ✓ | — | — | ✓ | ✓ |
| Médecin | Tous | — | ✓ | — | ✓ | ✓ | — | — | ✓ | — | — | — | ✓ | — | — | ✓ | — |
| Recruteur | Tous | — | ✓ | ✓ | — | — | — | — | ✓ | ✓ | ✓ | — | — | — | ✓ | ✓ | ✓ |
| Analyste | Tous | — | ✓ | — | — | — | — | ✓ | ✓ | ✓ | ✓ | — | — | — | ✓ | ✓ | ✓ |
| Joueur | Soi-même | — | — | — | ✓ | — | ✓ | — | ✓ | — | — | — | — | — | — | — | — |
<!-- GENERATED:END -->

## Comment lire ce tableau

- **Portée postes** : les coachs de poste ne voient et ne modifient que leurs joueurs (ex. le coach des gardiens ne voit que les gardiens). Le joueur ne voit que **son** profil.
- **ManageUsers** : créer des comptes, gérer les utilisateurs, et l'onglet Paramètres > Données (sauvegarde, restauration, réinitialisation).
- **EditScoringSettings** : modifier les poids et seuils du moteur (Paramètres > Pondérations/Seuils). Administrateur uniquement.
- **CreatePolls / Vote** : créer des sondages (Admin, HeadCoach, coachs de poste, Analyst, Recruteur) et voter (rôles staff listés).
- **EditPlayer** : importer des joueurs en CSV (Joueurs > Importer) en plus de la création unitaire.
- **ViewPublishedLineup** : lire les compositions tactiques publiées. Le joueur ne reçoit que celles qui le contiennent.

## Règles complémentaires appliquées dans les services

- Un coach de poste ne peut **publier** une composition (réservé à l'Administrateur et à l'entraîneur principal) : il crée des propositions visibles par le HeadCoach.
- Le médecin voit le **statut** médical (blessures) mais pas les montants des contrats ; le préparateur physique voit les blessures et la charge.
- Les montants des contrats sont masqués pour les rôles sans permission finance, même s'ils voient le joueur.
