# Guide des calculs — comprendre chaque chiffre

Chaque score de Vision est calculé en **C# pur** (`Vision.Application/Scoring`), déterministe : mêmes données → même résultat. L'interface **« Voir le détail du calcul »** (fiche joueur et Rapports) affiche toutes les valeurs intermédiaires ci-dessous pour le joueur sélectionné. Les exemples chiffrés utilisent un vrai joueur du seed : **Franck Biyik, ailier de 18 ans**.

---

## 1. Niveau actuel (CA)

**Idée** : noter chaque évaluation avec les attributs qui comptent vraiment pour le poste, puis pondérer dans le temps.

1. Pour chaque évaluation, on calcule une moyenne pondérée par les poids du poste (`Paramètres > Pondérations`) :
   `CA_évaluation = somme(poids × valeur) / somme(poids)` sur les attributs présents.
2. On garde les **3 dernières évaluations notées** et on les pondère **50 % / 30 % / 20 %** (renormalisés s'il y en a moins : 2 évaluations → 62,5 %/37,5 %).

**Exemple (Franck Biyik, ailier)** — poids ailier : Vitesse 5, Dribble 5, Centre 3, Agilité 3, Finition 2, Contrôle 2, Endurance 2, Vision 1, Décision 1 (total 24).

| Évaluation | Somme pondérée | ÷ poids | CA éval. | Coefficient |
|---|---|---|---|---|
| 21/11/2026 | 1817 | 24 | **75,7** | 50 % |
| 24/07/2026 | 1717 | 24 | **71,5** | 30 % |
| 26/03/2026 | 1624 | 24 | **67,7** | 20 % |

`CA = (0,5×75,7 + 0,3×71,5 + 0,2×67,7) / 1,0 = 72,85`

Sans évaluation : CA = 0. Avec une seule évaluation : elle compte à 100 %.

## 2. Potentiel (POT)

**Idée** : un jeune joueur a une marge de progression liée à son âge, modulée par sa tendance récente.

- **Marge d'âge** : 18 pts à 16 ans, 14 à 18 ans, 10 à 20 ans, 8 à 21 ans, 6 à 22 ans, 4 à 23 ans, 3 à 24 ans, 2 à 25 ans, 0 au-delà.
- **Tendance** : régression linéaire des CA par évaluation dans le temps → pente en points par 6 mois, convertie en facteur borné [0 ; 1] : `facteur = clamp(pente / 3, 0, 1)`. Moins de 2 évaluations → facteur neutre 0,5.
- **Formule** : `POT = clamp(CA + marge × (0,5 + 0,5 × facteur), 0, 100)`

**Exemple** : Franck Biyik, 18 ans, pente +6,12 pts/6 mois → facteur 1,0 (plafonné).
`POT = 72,85 + 14 × (0,5 + 0,5×1,0) = 72,85 + 14 = 86,85`

Sans aucune évaluation, le potentiel vaut le CA (donc 0).

## 3. Performance (PI)

**Idée** : les **10 derniers matchs d'au moins 20 minutes**, quatre composantes pondérées selon le poste.

1. **Note** : moyenne des notes pondérée par les minutes, × 10.
2. **Productivité** : `(buts + 0,7×passes décisives + 0,15×passes clés) par 90 min`, divisée par la référence du poste (attaquant 0,80 ; ailier 0,60 ; milieu offensif 0,50 ; milieu central 0,30 ; latéral 0,20 ; milieu défensif 0,15 ; central 0,10), × 100, bornée [0 ; 100].
3. **Défense** : `(tacles + interceptions) par 90` ÷ référence du poste (central 5 ; milieu défensif 6 ; latéral/milieu central 4 ; offensif/ailier 2 ; attaquant/gardien 1), × 100, bornée.
4. **Passes** : précision = réussies/tentées × 100. **Ignorée si moins de 20 passes tentées** (son poids est redistribué sur les trois autres).

Poids par poste (note/productivité/défense/passes) : attaquant 35/50/5/10, ailier 35/40/10/15, milieu offensif 35/35/10/20, milieu central 35/20/25/20, milieu défensif 35/10/35/20, latéral 35/15/35/15, défenseur central 35/5/45/15.

**Gardien** : `PI = 50 % × note + 50 % × score d'arrêts`, où `score d'arrêts = clamp((arrêts/(arrêts+buts encaissés) − 0,5)/0,4×100, 0, 100)` (ou la note si aucun tir à arrêter).

**Exemple** : 10 matchs, note ×10 = 73,1 ; productivité brute 1,31/90 → score 100 (plafonné, référence ailier 0,60) ; défense brute 1,81/90 → 90,5 ; précision 86,8 % (310 passes).
`PI = 0,35×73,1 + 0,40×100 + 0,10×90,5 + 0,15×86,8 = 87,65`

Sans match d'au moins 20 minutes : pas de performance (voir §4).

## 4. Score de talent

`Talent = 0,45×CA + 0,30×POT + 0,25×PI` (coefficients modifiables dans Paramètres).

**Sans performance** (aucun match retenu), les coefficients sont renormalisés : `(0,45×CA + 0,30×POT) / 0,75`.

**Exemple** : `0,45×72,85 + 0,30×86,85 + 0,25×87,65 = 80,75`

## 5. Confiance (0 à 1)

`Confiance = 0,4×min(1, évaluations/3) + 0,4×min(1, matchs/10) + 0,2×min(1, minutes/900)`

Franck Biyik : 3 évaluations (0,40) + 10 matchs (0,40) + 880 min environ (0,18) = **0,98**. Une confiance < 0,5 bloque une recommandation ferme (« Données à compléter »).

## 6. Risque de blessure (0 à 100)

`Risque = clamp(10×blessures 12 mois + 0,3×jours perdus 12 mois + 12×zones récidivantes + risque d'âge, 0, 100)`

- Zones récidivantes : parties du corps blessées au moins 2 fois en 24 mois.
- Risque d'âge : +8 dès 29 ans, +15 dès 32 ans.
- Niveaux : **Faible** < 25, **Modéré** 25–54, **Élevé** ≥ 55 (seuils modifiables dans Paramètres > Seuils).

## 7. Profil et recommandation

Première règle vraie dans cet ordre (Paramètres > Seuils pour les valeurs) :

1. **Pépite** : âge ≤ 21 ans, potentiel ≥ 80, talent ≥ 65
2. **Élite confirmé** : âge ≥ 22 ans, talent ≥ 80
3. **Jeune à suivre** : âge ≤ 21 ans, potentiel ≥ 72
4. **Titulaire fiable** : talent ≥ 65
5. **Joueur de rotation** : talent ≥ 50
6. Sinon **Profil limité**

Recommandation : Pépite/Élite → « Recrutement conseillé » (sauf risque élevé → « À suivre de près », confiance faible → « Données à compléter ») ; Jeune à suivre/Titulaire → « À suivre de près » ; Rotation → « À observer » ; Limité → « À écarter ».

Franck Biyik : 18 ans, POT 86,85 ≥ 80, talent 80,75 ≥ 65 → **Pépite**, recommandation « Recrutement conseillé » (confiance 0,98, risque 0).

## 8. Changer un poids ou un seuil : que se passe-t-il ?

Tout se fait dans **Paramètres** (Administrateur) :

- **Pondérations** : curseurs par poste (la normalisation est automatique : seuls les rapports entre poids comptent). Augmenter le poids de la Vitesse chez les ailiers rend le CA plus sensible aux notes de vitesse.
- **Score de talent** : les trois coefficients (somme librement ajustée ; sans performance ils sont renormalisés). Exemple : passer la performance de 0,25 à 0,40 récompense les joueurs en forme du moment au détriment du potentiel.
- **Seuils** : âge « jeune », seuils de profil, confiance minimale, seuils de risque (25/55). Baisser `GemMinPotential` de 80 à 75 élargit le profil Pépite.
- Les changements s'appliquent aux calculs suivants (les historiques `PlayerSnapshot` ne sont pas réécrits).

## 9. Lire le benchmark anonyme (« Mes comparaisons »)

Le benchmark compare le joueur à une **cohorte de joueurs comparables** (même poste, âge ±1 an, taille ±5 cm), hors lui-même, hors archivés. Pour chaque indicateur : sa valeur, la moyenne et la médiane du groupe, et son **percentile** (part du groupe en dessous de lui, égalités comptées pour moitié). Les bandes : ≥ 90 « nettement au-dessus », ≥ 65 « au-dessus », 35–64 « dans la moyenne », 10–34 « en dessous », < 10 « nettement en dessous ».

- **K-anonymat** : la cohorte compte au moins 5 joueurs, sinon les critères s'élargissent par étapes (sans la taille, âge ±2, ±3, poste seul) et c'est **affiché** (« échantillon élargi »). Sous 5 joueurs même élargi : aucun chiffre, « échantillon insuffisant ».
- Le joueur ne reçoit **que des agrégats** : jamais de nom, club, date de naissance ou valeur individuelle d'un autre joueur. La version staff (fiche joueur, onglet Benchmark) ajoute la liste nominative de la cohorte, dans la portée du rôle.
- Les phrases sont produites par un gabarit déterministe ; l'IA (si configurée) ne fait que **reformuler** ces agrégats en texte motivant.

## 10. La proposition automatique du onze

`LineupSuggester` affecte les joueurs aux postes de la formation :

1. Il ne retient que les joueurs **Disponibles** et **Réserve** (jamais les Indisponibles : blessure active).
2. Score effectif = talent − 8 si le joueur joue hors de son poste secondaire − 12 s'il est Réserve (risque élevé ou charge > 270 min/7 jours).
3. Affectation gloutonne (postes les plus contraints d'abord) puis **amélioration locale** (remplacements, échanges, déplacements) jusqu'à optimum local — résultat identique à chaque exécution (égalités départagées par l'identifiant).
4. Il complète 7 remplaçants (disponibles d'abord, gardien garanti) et désigne le capitaine (meilleur Leadership parmi les titulaires).
5. Chaque poste reçoit une justification en français (« meilleur niveau du poste : 86, disponible », « poste secondaire (malus de 8 points) : … »).
