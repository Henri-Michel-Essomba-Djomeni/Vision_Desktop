# Licences tierces — Vision 1.0.0

Vision est une application de bureau Windows (WPF/.NET) développée dans le cadre du projet KEYCE par Essomba Djomeni Henri Michel (Sperline). Elle embarque les composants tiers suivants :

## QuestPDF (licence Community)
Génération des documents PDF (rapports joueurs, compositions). Licence gratuite « Community » selon les conditions de l'éditeur (QuestPDF), commerciale au-delà de certains seuils d'usage. Voir https://www.questpdf.com/license.html

## FFmpeg (GPL / LGPL)
Moteur externe d'extraction d'images, de miniatures et de conversion vidéo, copié dans `tools/ffmpeg/` lors de la publication lorsqu'il est présent. Projet open source sous licence GPL v2+ / LGPL v2.1+ selon les composants. Voir https://ffmpeg.org/legal.html

## Entity Framework Core (MIT)
Accès aux données et migrations EF Core. Licence MIT, Microsoft Corporation.

## SQLite (domaine public) et SQLitePCLRaw (MIT)
Base de données embarquée locale et son interopérabilité .NET. SQLite est dans le domaine public ; SQLitePCLRaw est sous licence MIT.

## BCrypt.Net-Next (MIT)
Hachage des mots de passe des comptes utilisateurs. Licence MIT.

## CommunityToolkit.Mvvm (MIT)
Boîte à outils MVVM moderne (propriétés observables, commandes) utilisée par les ViewModels. Licence MIT, Microsoft.

## CsvHelper (MIT)
Lecture et écriture des fichiers CSV (import de joueurs, exports). Licence MIT, Joshua Close.

## System.Speech et runtime .NET (MIT / licences Microsoft)
Synthèse vocale Windows et runtime .NET embarqué dans la publication auto-contenue. Le runtime .NET est publié sous licence MIT ; System.Speech fait partie de l'écosystème Microsoft.

## Microsoft.Extensions.Hosting (MIT)
Hôte générique et injection de dépendances. Licence MIT, Microsoft Corporation.
