![PioneerPlanner](banner.png)

![Version](https://img.shields.io/badge/Version-0.2.0--alpha-0891b2)
![Windows](https://img.shields.io/badge/Windows-x64-0078D6)
![Languages](https://img.shields.io/badge/Languages-English%20%2F%20French-blue)
![Price](https://img.shields.io/badge/Price-Free-green)
![Source](https://img.shields.io/badge/Source-Available-66528C)

# PioneerPlanner

**Current release:** [v0.2.0-alpha](https://github.com/PioneerPlanner/PioneerPlanner/releases/tag/v0.2.0-alpha) — Windows x64 pre-release. The public application source snapshot is available separately. See [BUILD.md](BUILD.md) and [DATA-SOURCES.md](DATA-SOURCES.md).

A free, unofficial Windows character planner for **Phantasy Star Online Episode I & II on GameCube**. Plan your characters, track materials, simulate MAG feeding and find builds suited to your goals. The application works offline and does not modify the game or its saves.

[Download PioneerPlanner v0.2.0-alpha](https://github.com/PioneerPlanner/PioneerPlanner/releases/tag/v0.2.0-alpha) · [Report a bug](https://github.com/PioneerPlanner/PioneerPlanner/issues) · [Français](#français)

### Game version and data sources

PioneerPlanner is designed primarily for the original GameCube version of PSO Episode I & II, including its offline gameplay. Its reference data includes tables extracted from the GameCube game (notably character progression and enemy parameters), supplemented by calculated values and community technical references. It is not a Blue Burst planner. Xbox, PC and private-server-specific changes are not guaranteed to match the GameCube rules. Some values still require console verification. See [CREDITS.md](CREDITS.md) and [DATA-SOURCES.md](DATA-SOURCES.md) for provenance and redistribution limitations.

## What's new in v0.2.0-alpha

- **Character management:** all 12 classes, level progression, stat caps, material limits and inference, MAG and Unit stat bonuses, local saves, search and sorting.
- **MAG manager:** browse forms, evolutions, feeding tables and Photon Blasts; simulate individual or batch feeds, selected MAG cell evolutions and saved MAGs.
- **MAG planner:** 1,962 reference routes with automated replay checks; search for custom stat distributions, specified Photon Blasts and rare forms, with owner transfers when needed and allowed. Exact routes are verified against the simulator; an unsuccessful bounded search does not mean a route is impossible.
- **Automatic character optimizer:** plan materials, MAG stats and Units for new or existing characters, preserve consumed materials, select priorities and locked resources, compare up to four builds, save and export builds, and associate a target build with a character.
- **Interface:** redesigned home dashboard, dedicated character roster, English and French. The first launch follows the Windows UI language (French or English fallback); users can change it in Settings.

## Screenshots

### Character optimizer
![Automatic build recommendation](screenshots/optimizer-result.png)

### MAG feeding simulator
![MAG simulator](screenshots/mag-simulator.png)

### Command center
![Home dashboard](screenshots/home.png)

[See all 12 screenshots](screenshots/README.md).

## Source and transparency

PioneerPlanner is independently designed and developed with assistance from ChatGPT (OpenAI), as detailed in [CREDITS.md](CREDITS.md).

PioneerPlanner uses a [source-available license](LICENSE.txt), not an open-source license. You can inspect, compile and modify the covered code for personal non-commercial use, subject to the license and third-party rights. The source review snapshot omits game data and artwork pending redistribution review; it is not a complete runnable build. See [DATA-SOURCES.md](DATA-SOURCES.md) and [BUILD.md](BUILD.md).

Character saves and preferences are local. The application is designed for offline use and does not require an account. No network or telemetry implementation was identified in the preliminary source inspection; this is not a security certification of a compiled binary.

## Installation

Download the [Windows x64 release ZIP](https://github.com/PioneerPlanner/PioneerPlanner/releases/tag/v0.2.0-alpha), extract **the entire archive** into a folder, then run `PioneerPlanner.exe`. Keep the `Data` directory beside the executable. The portable self-contained release includes the required .NET runtime. No game installation or online account is required to use the planner.

Your character saves and language preference are stored locally under `%LOCALAPPDATA%\PioneerPlanner`. Back up that folder before upgrading; do not delete it if you want to keep your characters. Keep copies of any exported build or MAG files as well.

## Alpha limitations

- Some progression data, especially intermediate natural ATA values, may still need verification against the console game.
- The optimizer and the route search use bounded/heuristic methods: they do not guarantee a globally optimal build or a route for every requested target.
- Weapon and armor stats, special Unit effects and +/- variants are not fully simulated.
- The MAG simulator includes cell evolutions; the route planner does not yet plan cell use.
- Item encyclopedia, drop tables, bestiary, shops and Tekker are not yet available in the interface. Server-specific features such as SCHTserv's The Mag Farm are not implemented.

## Feedback and roadmap

Feedback and reproducible bug reports are welcome. Include the application version, class, Section ID, level, target stats and steps to reproduce when relevant. The next development phase focuses on the item encyclopedia, drop tables and bestiary, then shops, Tekker and farming goals.

See [CHANGELOG.md](CHANGELOG.md), [CREDITS.md](CREDITS.md) and [LICENSE.txt](LICENSE.txt).

PioneerPlanner is an independent fan project, not affiliated with or endorsed by SEGA or Sonic Team. Phantasy Star Online and original game resources belong to their respective rights holders.

---

## Français

**Version actuelle :** [v0.2.0-alpha](https://github.com/PioneerPlanner/PioneerPlanner/releases/tag/v0.2.0-alpha) — préversion Windows 64 bits. Le code applicatif est consultable séparément.

PioneerPlanner est conçu et développé de manière indépendante avec l’assistance de ChatGPT (OpenAI), comme indiqué dans les [crédits](CREDITS.md).

Le code est proposé sous une [licence à code source accessible](LICENSE.txt), et non une licence open source. La consultation, la compilation et les modifications personnelles non commerciales sont autorisées dans les limites de cette licence. Le dossier de revue ne contient pas les données du jeu ni les illustrations binaires en attente de vérification des droits. Il ne constitue pas une distribution exécutable complète. Les sauvegardes et préférences sont locales. Voir les [12 captures](screenshots/README.md), les [provenance des données](DATA-SOURCES.md) et les [instructions de compilation](BUILD.md).

PioneerPlanner est un outil gratuit et non officiel pour **Phantasy Star Online Episode I & II sur GameCube**, disponible sous Windows et utilisable hors ligne. Il ne modifie ni le jeu ni ses sauvegardes.

### Version du jeu et provenance des données

PioneerPlanner est conçu principalement pour la version GameCube originale de PSO Episode I & II, notamment pour le jeu hors ligne. Ses données de référence comprennent des tables extraites du jeu GameCube (notamment la progression des personnages et les paramètres des monstres), complétées par des valeurs calculées et des références techniques communautaires. Il n'est pas conçu pour Blue Burst. Les règles propres aux versions Xbox, PC et aux serveurs privés peuvent différer ; leur compatibilité n'est pas garantie. Certaines valeurs restent à vérifier sur console. Voir les [crédits](CREDITS.md) et la [provenance des ressources](DATA-SOURCES.md).

### Nouveautés de la v0.2.0-alpha

- Gestion des 12 classes : progression, plafonds, matériaux, MAG, Units, sauvegarde locale, recherche et tri.
- Gestionnaire de MAGs : formes, évolutions, tables de nourrissage, Photon Blasts, simulation et certaines évolutions par cellule.
- Planificateur de MAGs : 1 962 recettes de référence contrôlées par rejeu automatisé, recherche de répartitions personnalisées, formes rares et transferts autorisés.
- Optimiseur automatique : matériaux, MAG et Units, prise en compte des ressources consommées, priorités et contraintes, comparaison de quatre builds, sauvegarde, export et suivi d'un objectif.
- Nouvelle page d'accueil, liste de personnages indépendante, interface française et anglaise. La langue de Windows est détectée au premier lancement ; l'anglais est utilisé si elle n'est pas prise en charge. La langue reste modifiable dans les paramètres.

### Installation et sauvegardes

[Télécharger la v0.2.0-alpha pour Windows 64 bits](https://github.com/PioneerPlanner/PioneerPlanner/releases/tag/v0.2.0-alpha), extraire intégralement le ZIP et lancer `PioneerPlanner.exe`. Laisser le dossier `Data` à côté de l'exécutable. La distribution autonome embarque le runtime .NET nécessaire.

Avant une mise à jour, sauvegarder `%LOCALAPPDATA%\PioneerPlanner` et ses fichiers de builds/MAGs exportés. Ne pas supprimer ce dossier pour conserver les personnages et préférences.

### Limites et suite du projet

La version reste en Alpha. Certaines données de progression (notamment l'ATA naturel intermédiaire) doivent encore être vérifiées sur console. L'optimiseur et le planificateur utilisent des recherches limitées : ni l'optimum global ni la découverte de tous les parcours possibles ne sont garantis. Les armes, armures et effets spéciaux d'Units ne sont pas entièrement pris en charge. La planification des cellules de MAG et The Mag Farm ne sont pas intégrés. Les encyclopédies d'objets, drops, bestiaire, boutiques, Tekker et objectifs de farm sont prévus pour la suite.

Les [signalements de bugs et suggestions](https://github.com/PioneerPlanner/PioneerPlanner/issues) sont les bienvenus. Voir aussi les [crédits](CREDITS.md) et les [conditions d'utilisation](LICENSE.txt).

PioneerPlanner est indépendant de SEGA et Sonic Team. Les ressources originales du jeu appartiennent à leurs ayants droit.
