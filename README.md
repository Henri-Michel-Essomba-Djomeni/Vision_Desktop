# Vision

**Détectez le talent. Pilotez la carrière.**

Application de bureau Windows (C# / WPF, .NET 10, MVVM) de gestion de carrière de footballeur et de détection de talents, avec base locale SQLite — fonctionne hors ligne. Projet individuel KEYCE — auteur : Essomba Djomeni Henri Michel (Sperline). Version 1.0.0.

## Lancer en développement

```powershell
dotnet build Vision.slnx
dotnet test Vision.slnx
dotnet run --project Vision.Desktop
```

Au premier lancement, un écran sombre « Préparation des données… » s'affiche pendant les migrations et la création des données de démonstration (140 joueurs fictifs déterministes). Les lancements suivants sautent directement à la fenêtre de connexion (< 5 s en version publiée).

## Installer (utilisateur final)

1. Installer **Inno Setup 6** depuis https://jrsoftware.org/isinfo.php
2. Générer l'installeur : `powershell -File scripts\build-installer.ps1` → `installer\output\Vision-Setup-1.0.0.exe`
3. Lancer l'installeur : installation **par utilisateur** dans `%LocalAppData%\Programs\Vision`, sans droits administrateur. La désinstallation **conserve** les données (`%LocalAppData%\Vision`).

Publication seule (sans installateur) : `powershell -File scripts\publish.ps1` → `publish\Vision.Desktop.exe` (auto-contenu win-x64). Placez `ffmpeg.exe`/`ffprobe.exe` dans `tools\ffmpeg\` avant publication pour embarquer la vidéo.

## Comptes de démonstration

| Compte | Mot de passe | Rôle |
|---|---|---|
| `admin` | `Vision2026!` | Administrateur (tout, paramètres, données) |
| `coach` | `Coach2026!` | Entraîneur principal |
| `coach.gardiens` | `Gardiens2026!` | Coach des gardiens |
| `coach.defense` | `Defense2026!` | Coach des défenseurs |
| `coach.milieu` | `Milieu2026!` | Coach du milieu |
| `coach.attaque` | `Attaque2026!` | Coach des attaquants |
| `prepa` | `Prepa2026!` | Préparateur physique |
| `medecin` | `Medecin2026!` | Médecin |
| `scout` | `Scout2026!` | Recruteur |
| `analyste` | `Analyste2026!` | Analyste |
| `president` / `vp` | `President2026!` / `Vice2026!` | Président / Vice-président |
| `joueur.<nom>.<nom>.n` | `Joueur2026!` | Joueur (portail personnel) |

La plupart imposent un changement de mot de passe à la première connexion.

## Documentation

- [Guide utilisateur](docs/GUIDE_UTILISATEUR.md) — chaque écran par rôle, comment ajouter chaque donnée, erreurs courantes
- [Guide des calculs](docs/GUIDE_CALCULS.md) — formules expliquées avec un exemple chiffré réel (niveau, potentiel, performance, talent, risque, benchmark, proposition du onze)
- [Guide technique](docs/GUIDE_TECHNIQUE.md) — carte du code, recettes (ajouter un poste/un rôle/une permission/un écran/une migration), commandes, secrets, journaux
- [Rôles et permissions](docs/ROLES_ET_PERMISSIONS.md) — matrice générée depuis le code (vérifiée par un test)
- [Scénario de démonstration (12 min)](docs/DEMO_SCRIPT.md) — pas à pas + 10 questions probables du jury
- [Checklist finale](docs/CHECKLIST_FINAL.md) — contrôle avant présentation
- [Licences tierces](THIRD_PARTY_LICENSES.md)

## Fonctionnalités

- Scoring explicable (CA, potentiel, performance, talent) avec **détail du calcul** pour chaque joueur, justification structurée, PDF et lecture vocale française
- Détection de talents, comparateur, rapports, shortlists, carrière, médical, contrats
- Vidéo : import avec consentement, marqueurs au clavier, statistiques, découpe, analyse IA indicative (Anthropic/Gemini ou mode démo)
- Tactique : terrain glisser-déposer, proposition automatique du onze, compositions, publication notifiée, stratégies, séances
- Benchmark anonyme entre joueurs comparables (k-anonymat ≥ 5), portail joueur complet (Mon espace)
- Sondages du staff, notifications in-app + Telegram (DPAPI), promotion pack/vitrine/YouTube
- Sauvegarde/restauration `.visionbackup` (Admin, audité), import CSV de joueurs, démarrage rapide (< 5 s en régime établi)

## Données et secrets

- Base : `%LocalAppData%\Vision\vision.db` · Vidéos : `%LocalAppData%\Vision\media` · Promotion : `%LocalAppData%\Vision\promotion` · Journaux : `%LocalAppData%\Vision\logs`
- Secrets (clés IA, jeton Telegram, jetons YouTube) : chiffrés DPAPI dans `%LocalAppData%\Vision\secrets.bin`, jamais en base ni dans les journaux, jamais inclus dans les sauvegardes
