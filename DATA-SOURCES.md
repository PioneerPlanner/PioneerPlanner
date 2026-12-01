# Data sources / Provenance des données

## English

PioneerPlanner is an independent fan project designed primarily for the original GameCube version of *Phantasy Star Online Episode I & II*. The application combines game-derived reference tables, community technical references and calculations implemented for the planner.

| Data | Source or implementation |
|---|---|
| Character progression (`characters.json`) | GameCube `levels.bin`; technical references to newserv `LevelTable.cc` V3 constants and `advance_to_level`. |
| Enemy parameters (`enemies.json`) | GameCube BattleParamEntry files; technical reference to newserv `EnemyType.cc`. |
| Item and MAG tables | Game-related reference tables; exact upstream file/version is not fully documented. |
| Drop, shop and Tekker tables | Game-related reference tables; detailed provenance remains to be established. |
| English/French game text | Collections of game text and keyboard data. |
| MAG recipes (`mag_recipes.json`) | Recipe catalog produced for the project using game reference tables. |
| Artwork and Section IDs | Game-related iconography; binary artwork is not included in the public source snapshot. |

The [newserv project](https://github.com/fuzziqersoftware/newserv) is MIT-licensed. Its license does not itself grant permission to redistribute SEGA game data. Any copied or adapted upstream code must retain applicable notices; exact upstream revisions and artwork provenance still need verification.

### Public source and distribution

The v0.2.0-alpha public application source snapshot excludes the 18 JSON files in `PioneerPlanner/Data/` and binary project artwork. The 12 application screenshots are included as documentation. The snapshot is not a complete runnable distribution: see [BUILD.md](BUILD.md) for requirements.

The project license applies only to original material covered by [LICENSE.txt](LICENSE.txt), not to third-party game content. Redistribution rights for the omitted data and artwork have not been established. A complete data archive or executable containing those resources should be distributed only once the applicable rights are confirmed or the resources are replaced with lawful alternatives. Some game values also remain subject to console verification.

*Phantasy Star Online* and its original resources belong to their respective rights holders. PioneerPlanner is not affiliated with or endorsed by SEGA or Sonic Team.

## Français

PioneerPlanner est un projet de fans indépendant, conçu principalement pour la version GameCube originale de *Phantasy Star Online Episode I & II*. Il combine des données de référence issues du jeu, des références techniques communautaires et des calculs propres au planificateur.

| Données | Provenance ou réalisation |
|---|---|
| Progression des personnages | Fichier GameCube `levels.bin` et références techniques à newserv (`LevelTable.cc`, V3). |
| Paramètres des monstres | Fichiers GameCube BattleParamEntry et référence à `EnemyType.cc` de newserv. |
| Objets et MAGs | Tables liées au jeu ; fichiers et versions d'origine à préciser. |
| Drops, boutiques et Tekker | Tables liées au jeu ; provenance détaillée à compléter. |
| Textes anglais et français | Collections de textes et de données clavier du jeu. |
| Recettes de MAGs | Catalogue réalisé pour PioneerPlanner à partir des tables de référence. |
| Illustrations et Section IDs | Iconographie liée au jeu ; les illustrations binaires sont absentes du dépôt public. |

[newserv](https://github.com/fuzziqersoftware/newserv) est sous licence MIT. Cette licence ne couvre pas automatiquement les données du jeu SEGA. Les mentions de licence applicables au code tiers doivent être conservées ; les révisions d'origine et la provenance des illustrations restent à vérifier.

### Code public et distribution

Le code applicatif public de la v0.2.0-alpha ne contient pas les 18 fichiers JSON du dossier `PioneerPlanner/Data/` ni les illustrations binaires du projet. Les 12 captures d'écran sont fournies à titre de documentation. Ce dépôt n'est donc pas une distribution exécutable complète ; voir [BUILD.md](BUILD.md).

La [licence du projet](LICENSE.txt) couvre uniquement les éléments originaux qui en relèvent, et non les ressources tierces. Les droits de redistribution des données et illustrations non incluses restent à confirmer avant de distribuer une archive complète ou un exécutable qui les contient. Certaines valeurs du jeu restent également à vérifier sur console.

*Phantasy Star Online* et ses ressources originales appartiennent à leurs ayants droit. PioneerPlanner n'est ni affilié à SEGA ou Sonic Team, ni approuvé par ces derniers.

See also / Voir aussi : [CREDITS.md](CREDITS.md).
