# Data sources / Provenance des données

PioneerPlanner combines game-derived references, community technical references and project calculations. / PioneerPlanner combine des références issues du jeu, des références communautaires et des calculs propres au projet.

| File / Fichier | Declared provenance / Provenance déclarée |
|---|---|
| characters.json | GameCube levels.bin; newserv LevelTable.cc V3; calculated progression / progression calculée |
| enemies.json | GameCube BattleParamEntry; newserv EnemyType.cc |
| common.json | Game-derived differential common tables; newserv CommonItemSet.cc format reference |
| drops_standard.json | Normalized game-derived rare drop tables / tables de drops rares normalisées |
| items.json, items_catalog.json | Game-derived parameters and enriched bilingual catalog / paramètres du jeu et catalogue enrichi bilingue |
| mag_recipes.json | Project-generated routes from reference inputs / parcours calculés par le projet |
| text_en.json, text_fr.json | Game text collections / collections de textes du jeu |

Exact revisions, extraction chains and redistribution grounds are not fully established. / Les révisions exactes, chaînes d'extraction et fondements de redistribution ne sont pas entièrement établis. The newserv MIT license does not extend automatically to SEGA data. / La licence MIT de newserv ne couvre pas automatiquement les données SEGA.

The proposed reduced binary uses these nine data files. The source review snapshot excludes Data and binary artwork; it still contains references and vector drawings requiring review. The development project retains all eighteen original files. / Le candidat binaire réduit utilise ces neuf fichiers. Le lot source de revue exclut Data et les illustrations binaires, mais conserve des références et tracés vectoriels à examiner. Les dix-huit fichiers originaux restent en développement.

Credits and attribution do not establish permission. / Les crédits ne valent pas autorisation. See CREDITS.md and LEGAL-FR-EN.md.
