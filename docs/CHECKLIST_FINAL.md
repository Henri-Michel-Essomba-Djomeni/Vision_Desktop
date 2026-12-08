# Checklist finale — avant la présentation

À cocher dans l'ordre, sur la machine de présentation (ou une machine propre).

## Installation et démarrage

- [ ] L'installateur `Vision-Setup-1.0.0.exe` est généré (`powershell -File scripts\build-installer.ps1`, Inno Setup 6 installé) ou la publication `publish\` est prête
- [ ] Installation sur une **machine propre** (ou un autre profil utilisateur) : raccourcis créés, premier lancement avec l'écran « Préparation des données… », fenêtre de connexion affichée sans crash
- [ ] 2e lancement : fenêtre en **moins de 5 secondes**, aucun écran de chargement
- [ ] Les comptes de démonstration fonctionnent (`admin`, `coach`, `coach.gardiens`, `medecin`, `scout`, `joueur.…`) et les changements de mot de passe imposés sont connus

## Voix et vidéo

- [ ] **Voix française** installée (Paramètres Windows > Heure et langue > Voix) : les boutons « Écouter » fonctionnent sur une fiche joueur et dans Rapports
- [ ] **FFmpeg** présent : vérifier `tools\ffmpeg\ffmpeg.exe` dans le dépôt (copié par `publish.ps1`) ou chemin configuré ; un import vidéo affiche miniature et durée
- [ ] Un clip de démonstration est prêt (import avec consentement coché), marqueurs testés au clavier (D/P/T/X/G/E/N)

## IA, Telegram, YouTube

- [ ] **Clé IA** configurée dans Paramètres > Intégrations (Anthropic ou Gemini) **ou mode démonstration activé** : l'analyse vidéo produit un résultat étiqueté correctement
- [ ] Avis de confidentialité IA accepté pour le fournisseur utilisé (sinon le dialogue s'affiche au premier usage)
- [ ] **Bot Telegram** créé (BotFather), jeton renseigné dans Paramètres > Intégrations, bouton « Tester » vert ; un compte joueur de démo est lié (code à 6 chiffres) si la liaison est montrée
- [ ] **Compte YouTube** (si la promotion YouTube est présentée) : projet Google Cloud avec OAuth « application de bureau », identifiant/secret renseignés, avertissement « application non vérifiée » anticipé (vidéos privées par défaut dans la démo)

## Données et sécurité

- [ ] **Sauvegarde** de la base de démonstration créée via Paramètres > Données (fichier `.visionbackup` copié sur la machine de présentation)
- [ ] Restauration testée une fois (le redémarrage proposé fonctionne)
- [ ] Aucun secret dans la sauvegarde (vérifier : le fichier ne contient pas les clés — il ne copie que la base)
- [ ] Le mot de passe de l'administrateur de présentation est connu et noté hors application

## Contenu de démo

- [ ] Le joueur « pépite » du seed (ailier de 18 ans) est identifiable en Détection de talents (filtre < 21 ans)
- [ ] Une composition tactique est prête à publier (ou à proposer avec `coach.gardiens` puis à publier avec `coach`)
- [ ] Un sondage visible par le joueur est prêt à voter/clore en direct
- [ ] Le PDF d'un rapport joueur et une image de terrain ont été exportés une fois (fonctionnent sans FFmpeg/clés)

## Repli si problème

- [ ] Mode démonstration IA activable en 10 secondes (Paramètres > Intégrations)
- [ ] Sans voix française : la lecture vocale affiche un message clair, le reste fonctionne
- [ ] Sans FFmpeg : l'import vidéo reste possible, seules miniatures/durée/conversion sont limitées
- [ ] Le journal des plantages est connu : `%LocalAppData%\Vision\logs\` (en cas de crash, le dialogue sombre propose de l'ouvrir)
