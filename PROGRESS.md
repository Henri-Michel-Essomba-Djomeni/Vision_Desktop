# PROGRESS.md
Dernière mise à jour : 04/12/2026
Phase en cours : 13c terminée (en attente validation / prochaine phase)
Prochaine action : validation utilisateur de la phase 13c, puis phase suivante du V2 selon VISION_V2_SPEC.md
Erreurs connues : aucune (build OK, 84 tests verts) ; avertissements NU1701 liés aux packages OpenTK/SkiaSharp.Views.WPF inutilisés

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
