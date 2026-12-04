# PROGRESS.md
Dernière mise à jour : 04/12/2026
Phase en cours : 13b terminée (13c en attente d'accord utilisateur)
Prochaine action : accord explicite de l'utilisateur avant de démarrer 13c (écran Utilisateurs, menus et tableaux de bord par rôle)
Erreurs connues : aucune (build OK, 74 tests verts) ; avertissements NU1701 liés au package LiveChartsCore.SkiaSharpView.WPF/OpenTK inutilisé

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
- [ ] Phase 13c - interface utilisateurs/menus/tableaux de bord par rôle (attente accord)
