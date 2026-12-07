# AGENT.md - Vision (reprise par une IA)
Voir le cahier des charges (source de verite). Regles : lire PROGRESS.md, une phase a la fois,
build + test avant de passer a la suivante, aucune logique metier dans les vues, moteur de scoring
en C# pur, code complet, identifiants en anglais, interface en francais, commentaires courts en francais,
un commit par phase sur dev (type(portee): description).
Commandes : dotnet build | dotnet test | dotnet run --project Vision.Desktop |
dotnet ef migrations add Nom --project Vision.Infrastructure --startup-project Vision.Desktop --output-dir Data/Migrations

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

19. Après chaque commit, lance `git push origin dev`. Si le push échoue (droits, réseau, sandbox), ne réessaie pas en boucle :
    dis-le clairement à la fin du rapport en donnant la commande exacte que l'étudiant doit lancer.

20. Toute modification d'une entité, d'une relation, d'un index ou d'un DbSet exige une migration EF dans le même commit ;
    ne jamais terminer une phase sans lancer `dotnet ef migrations add` si le modèle a changé, puis lancer l'application.

21. Toute liste déroulante affiche un texte lisible grâce à DisplayTextConverter (ou ToString surchargé) ;
    jamais d'objet brut, jamais de DisplayMemberPath avec le style global.
22. ViewModelBase.Title est le titre de la fenêtre ;
    les champs de saisie portent des noms propres et démarrent vides.
23. Avant le rapport d'une phase, ouvre CHAQUE écran créé ou modifié et vérifie : aucun « Type { Prop = »,
    aucun champ pré-rempli par erreur, aucun libellé tronqué, aucune information neutre en rouge,
    aucun texte sombre sur fond sombre.
