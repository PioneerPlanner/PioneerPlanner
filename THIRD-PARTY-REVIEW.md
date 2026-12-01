# Third-party review / Vérification des ressources tierces

Preliminary provenance audit, not legal clearance. The planned source review snapshot omits all 18 game-related JSON files under PioneerPlanner/Data and binary project artwork. Game references and vector Section ID renditions in the C# source also merit review; an exhaustive third-party code comparison has not been performed.

| Category | Provenance observed | Status |
|---|---|---|
| Character and enemy tables | GameCube levels.bin and BattleParamEntry; newserv technical references | Withheld pending review |
| Game texts | Collections of game text and keyboard data | Withheld |
| Item, MAG, drop, shop and Tekker tables | Exact upstream file/version not fully established | Withheld |
| MAG recipe catalog | Project recipes dependent on game tables | Withheld conservatively |
| Project binary artwork | Provenance not fully documented | Withheld |

[newserv](https://github.com/fuzziqersoftware/newserv) is MIT-licensed; that license does not automatically grant rights to SEGA game data. For copied/adapted upstream code, identify the exact revision and preserve applicable MIT notices. [SEGA streaming guidelines](https://support.sega.com/hc/en-us/articles/44194402112529-STREAMING-GUIDELINES) do not establish permission to redistribute extracted game tables. Obtain permissions or replace affected material with lawful alternatives before redistributing it. No full runnable v0.2.0-alpha release has been published on this branch.
