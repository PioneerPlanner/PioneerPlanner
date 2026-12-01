# Third-party review — publication gate / Vérifications avant publication

This is a preliminary provenance audit, not a legal clearance. The source review archive intentionally omits all 18 `PioneerPlanner/Data/*.json` files and binary artwork (`*.ico`, `*.png` inside the project). Do not publish the complete private archive by accident. The twelve application screenshots are included separately for documentation, not as game files. Section ID vector renditions and game references in the C# source also merit review before public distribution.

| Files or category | Evidence in local project | Status |
|---|---|---|
| `characters.json` | Metadata: GameCube levels.bin; newserv LevelTable.cc V3 constants and advance_to_level | Withheld; trace the extraction and rights |
| `enemies.json` | Metadata: GameCube BattleParamEntry files; newserv EnemyType.cc | Withheld; same review |
| `text_en.json`, `text_fr.json` | Collections of game text and keyboard data | Withheld; original expressive content may be protected |
| `items.json`, `items_catalog.json`, `mags.json` | Game-related item/MAG tables; exact upstream file/version not established | Withheld |
| `common.json`, `drops.json`, `drops_standard.json`, `shop_*.json`, `tekker.json` | Game-related drop/shop/Tekker tables, precise origin not fully documented | Withheld |
| `mag_recipes.json` | Project recipe catalog; depends on game tables | Withheld conservatively pending provenance confirmation |
| `Assets` and `PioneerPlanner.ico` | Image/icon provenance not fully documented; vector Section IDs referenced in C# | Binary images withheld; verify design rights |
| C# / XAML | Local V17.1.1 application implementation, references and audit notes retained | Candidate for review; no exhaustive third-party code comparison performed |

newserv is MIT-licensed ([repository](https://github.com/fuzziqersoftware/newserv)); this does not itself license SEGA game data. For copied/adapted upstream code, identify the exact revision and preserve applicable MIT copyright and license text. Do not apply the project license to third-party material. SEGA's published [streaming guidelines](https://support.sega.com/hc/en-us/articles/44194402112529-STREAMING-GUIDELINES) do not establish permission to redistribute extracted game tables. The applicable original GameCube terms and any permissions have not been established. GitHub [terms](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service) permit viewing/forking public repositories.

Before publishing the new binary OR full data archive: establish provenance/permissions, or replace/remove the affected materials with lawful alternatives. Get legal review if necessary. The current review snapshot is not the complete runnable distribution. The source review snapshot is published separately from the executable release.
