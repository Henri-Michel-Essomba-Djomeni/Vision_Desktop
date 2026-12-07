# Checklist UI — Phase 12b

## Contrôles obligatoires pour tout nouvel écran

- **Listes déroulantes lisibles** : aucun objet brut (« Type { Prop = »…) dans un ComboBox ou une
  liste ; le texte vient de `DisplayTextConverter` (propriétés Label, DisplayName, Name, FullName,
  Title, Text) ou d'un `ToString()` surchargé — jamais de `DisplayMemberPath` avec le style global.
  Vérifier aussi la zone de sélection fermée du ComboBox, pas seulement la liste ouverte.
- **Champs de saisie propres** : `ViewModelBase.Title` est le titre de la fenêtre, jamais un champ
  de formulaire ; les champs de saisie portent des noms propres (ex. `ClipTitle`, `NotificationTitle`)
  et démarrent vides (ou avec une valeur par défaut volontaire et documentée).
- **Libellés jamais tronqués sans issue** : largeurs minimales suffisantes + ellipse + infobulle avec
  le texte complet pour les colonnes et listes ; les mots de passe sont des `PasswordBox` d'une ligne,
  vidés après usage.
- **Niveaux de message respectés** : Info = gris-bleu, Succès = vert, Avertissement = orange,
  Erreur = rouge (voir `MessageLevel` dans `Mappers`) ; un état neutre (« non configuré ») n'est
  jamais rouge — seul un échec réel l'est.
- **Contraste et lisibilité** : aucun texte sombre sur fond sombre ; chaque écran créé ou modifié est
  ouvert et vérifié avant le rapport de phase (règle 23 de AGENT.md).
- **Menu latéral** : aucun élément coupé en haut quand le menu défile (marge haute suffisante) ;
  hauteur d'entrée compacte (36 px, marge 1).

| Écran | Corrections 12b | À vérifier à l'écran |
|---|---|---|
| Connexion | Styles sombres hérités de la 12a, champs lisibles | Saisie, focus, message d'erreur, bouton Se connecter |
| Tableau de bord | Couleurs de risque et badges unifiés | Cartes KPI, activité récente, alertes |
| Joueurs | Un seul bouton « Nouveau joueur » (barre du haut) ; colonne Nom ≥ 200 px avec ToolTip | Absence du doublon de bouton, noms longs tronqués avec info-bulle |
| Fiche joueur | Types d'étape de carrière corrigés (Formation, Définitif, Prêt, Transfert libre) | Radar, scores, historique et blocs vides |
| Détection de talents | Libellés « Âge maximum » alignés aux extrémités (15 ans / 40 ans) | Glissement du slider, résultats et liens |
| Comparateur | `SelectedValue` (Guid?) ; comparaison automatique ; doublon refusé ; radar superposé immédiat (#38BDF8, #F59E0B, #F43F5E) ; légende, attributs gagnés, écarts | Sélection 2 puis 3 joueurs, message masqué à partir de 2, tentative de doublon |
| Carrière | Badge de type coloré par étape ; état vide « Aucun contrat enregistré » | Chaque type d'étape, joueur sans contrat, objectifs |
| Médical | « Fiche » en LinkButton ; sélecteur affichant le nom du joueur | Lien vers la fiche, recherche du joueur dans la liste |
| Matchs | Virtualisation lignes/colonnes, défilement fluide sur 449 lignes ; « Voir » lisible ; accents corrigés | Défilement rapide, en-têtes alignés, bouton Voir |
| Shortlists | ListBox stylé (sélection PrimaryTint, jamais blanc) ; actions lisibles ; états vides | Création de liste, sélection, liste vide, joueur retiré |
| Rapports | Aperçu pleine largeur, corps ≥ 14 px, sections Résumé / Points forts / Points faibles / Âge et potentiel / Style / Alertes / Conclusion | Largeur du texte, retour à la ligne, radar, exports PDF/CSV |
| Utilisateurs | Badges et dialogues sombres | Création/modification, rôles et joueur associé |
| Paramètres | Champs et curseurs du design system | Sauvegarde, réinitialisation, confirmation |
| Barre latérale | Nom long tronqué + ToolTip complet | Réduire la fenêtre et survoler le nom |
| Dialogues (joueur, contrat, carrière, objectif, blessure, match, shortlist, export, confirmation) | `DialogService` sombre, boutons lisibles, aucun MessageBox système | Ouverture, validation, annulation, message de confirmation |
