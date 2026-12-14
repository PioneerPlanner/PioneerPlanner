![Version](https://img.shields.io/badge/Version-0.3.0--beta-0891b2)
![Windows](https://img.shields.io/badge/Windows-x64-0078D6)
![Languages](https://img.shields.io/badge/Languages-English%20%2F%20French-blue)
![Price](https://img.shields.io/badge/Price-Free-green)
![Source](https://img.shields.io/badge/Source-Available-66528C)

# PioneerPlanner v0.3.0-beta

Free, independent Windows x64 planner for **Phantasy Star Online Episode I & II on GameCube**. Offline, no account, no ads. Not affiliated with or endorsed by SEGA, Sonic Team or Nintendo.

## Download

[![Download PioneerPlanner v0.3.0-beta](https://img.shields.io/badge/Download-v0.3.0--beta%20%7C%20Windows%20x64-0891b2?style=for-the-badge)](https://github.com/PioneerPlanner/PioneerPlanner/releases/download/v0.3.0-Beta/PioneerPlanner-v.0.3.0-beta-win-x64.zip)

Portable ZIP · 54.70 MiB · Free · English / French

[Release notes and SHA-256 checksum](https://github.com/PioneerPlanner/PioneerPlanner/releases/tag/v0.3.0-Beta) · [All releases](https://github.com/PioneerPlanner/PioneerPlanner/releases)

## What's new since v0.2.0-alpha

- Item, equipment and monster encyclopedias, with cross-links and combination references.
- Drop chart across all ten Section IDs; 5,629 distinct local drop references.
- Global collection of 332 referenced item identities, with acquisition marks and farming goals.
- Global farming goals panel with all sources, Section ID filter and progression or probability sorting.
- Revised navigation and responsive character sheets, English/French UI.
- Version 2 local backups include collection and farming goals; older V1 backups preserve the current collection.
- Improved validation of saves, exports and recovery; existing character, optimizer and MAG features retained.

## Screenshots

### Drop chart

![Drop chart across ten Section IDs](screenshots/beta-0.3.0/drop-chart.webp)

### Item encyclopedia

![Item encyclopedia](screenshots/beta-0.3.0/item-encyclopedia.webp)

### Farming objectives

![Farming objectives](screenshots/beta-0.3.0/farming-objectives.webp)

[View all nine screenshots / Voir les neuf captures](screenshots/beta-0.3.0/README.md).

## Installation and updates

Download the [Windows x64 portable ZIP](https://github.com/PioneerPlanner/PioneerPlanner/releases/download/v0.3.0-Beta/PioneerPlanner-v.0.3.0-beta-win-x64.zip). Extract the entire archive, keeping Data and supplied DLLs beside PioneerPlanner.exe. No SDK is needed for the self-contained binary. Back up `%LOCALAPPDATA%\PioneerPlanner` and separate MAG/build exports before updating; installations on the same Windows account share local player data. Do not assume the previous alpha reads V2 backups.

### Windows SmartScreen

The portable executable is not digitally signed. Windows may show a SmartScreen warning. Use only the official GitHub release, compare the SHA-256 checksum provided for the download, and do not disable Windows security protections. If the file cannot be verified or the warning differs from the expected unknown-publisher warning, do not run it.

## Beta limitations

The model targets GameCube, not private-server-specific rules or Blue Burst. Drop rates use local tables and DAR where available for the Normal mode branch; boxes and some boss references remain raw or uncertain. The collection includes uncertain references. MAG transfer rounding and some console progression values remain unconfirmed. Searches are bounded and do not guarantee global optimality. Weapon/armor effects are not fully simulated in character calculations. Techniques, shops, Tekker and per-character inventory are planned, not implemented in this version.

Source is made available under [LICENSE.txt](LICENSE.txt), not an open-source license. A source snapshot without Data and binary artwork is not a complete runnable build. See [DATA-SOURCES.md](DATA-SOURCES.md), [CREDITS.md](CREDITS.md), [CHANGELOG.md](CHANGELOG.md) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Third-party rights are separate. Report reproducible problems via [GitHub Issues](https://github.com/PioneerPlanner/PioneerPlanner/issues), without private saves or personal details.

---

## Français

PioneerPlanner est un utilitaire communautaire gratuit, indépendant et hors ligne pour **Phantasy Star Online Episode I & II sur GameCube**, sous Windows x64. Sans compte ni publicité. Il n'est ni affilié ni approuvé par SEGA, Sonic Team ou Nintendo.

### Téléchargement

**[Télécharger PioneerPlanner v0.3.0-beta — Windows x64 (ZIP)](https://github.com/PioneerPlanner/PioneerPlanner/releases/download/v0.3.0-Beta/PioneerPlanner-v.0.3.0-beta-win-x64.zip)**

Version portable · 54,70 Mio · Gratuite · Français / anglais

[Notes de version et empreinte SHA-256](https://github.com/PioneerPlanner/PioneerPlanner/releases/tag/v0.3.0-Beta) · [Toutes les versions](https://github.com/PioneerPlanner/PioneerPlanner/releases)

### Nouveautés depuis la v0.2.0-alpha

- Encyclopédies des objets, équipements et monstres, avec liens croisés et combinaisons.
- Matrice de drop pour les dix Section IDs : 5 629 références locales distinctes.
- Collection globale de 332 identifiants référencés, suivi des acquisitions et des objectifs.
- Panneau de farm regroupant toutes les sources, filtre Section ID, tri par progression ou taux.
- Navigation et fiches personnages adaptatives, interface FR/EN.
- Sauvegardes locales V2 incluant collection et objectifs ; les archives V1 préservent la collection courante.
- Sécurisation des sauvegardes, exports et récupérations ; les fonctions précédentes restent disponibles.

### Installation et mise à jour

Télécharger le [ZIP portable Windows x64](https://github.com/PioneerPlanner/PioneerPlanner/releases/download/v0.3.0-Beta/PioneerPlanner-v.0.3.0-beta-win-x64.zip). Extraire intégralement le dossier et lancer PioneerPlanner.exe, sans déplacer Data ni les DLL. Le binaire autonome ne nécessite pas de SDK. Avant une mise à jour, sauvegarder `%LOCALAPPDATA%\PioneerPlanner` et les exports MAG/build séparés. Les installations d'un même compte Windows partagent les données du joueur. L'ancienne alpha ne prend pas nécessairement en charge les sauvegardes V2.

### Windows SmartScreen

L’exécutable portable n’est pas signé numériquement. Windows peut afficher un avertissement SmartScreen. Utiliser uniquement la release GitHub officielle, comparer l’empreinte SHA-256 fournie pour le téléchargement et ne pas désactiver les protections de Windows. Si le fichier ne peut pas être vérifié ou si le message est différent de l’avertissement attendu concernant un éditeur inconnu, ne pas l’exécuter.

[Voir les captures de la bêta](screenshots/beta-0.3.0/README.md).

### Limites de la bêta

Le modèle vise GameCube, pas Blue Burst ou les modifications propres aux serveurs privés. Les taux utilisent les données locales et les DAR disponibles pour la branche de mode Normal ; les caisses et certaines sources de boss restent brutes ou incertaines. La collection comprend ces sources. L'arrondi des transferts de MAGs et certaines valeurs de progression restent à confirmer sur console. Les recherches sont bornées et ne garantissent pas un optimum global. Les effets des armes et armures ne sont pas entièrement simulés. Les techniques, boutiques, Tekker et inventaires individuels restent prévus pour la suite.

Le code est consultable sous [licence à code source accessible](LICENSE.txt), et non open source. Le lot source sans données ni illustrations binaires n'est pas une distribution exécutable complète. Voir [DATA-SOURCES.md](DATA-SOURCES.md), [CREDITS.md](CREDITS.md), [CHANGELOG.md](CHANGELOG.md) et [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Les droits tiers restent distincts. Signaler les bugs reproductibles via [GitHub Issues](https://github.com/PioneerPlanner/PioneerPlanner/issues), sans données privées.
