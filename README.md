# PioneerPlanner

[![Download latest Windows x64](https://img.shields.io/badge/Download-Windows%20x64-0891b2?style=for-the-badge)](https://github.com/PioneerPlanner/PioneerPlanner/releases/latest) ![Version](https://img.shields.io/badge/Version-1.0.1-0891b2) ![Languages](https://img.shields.io/badge/Languages-EN%20%2F%20FR-blue) ![Offline](https://img.shields.io/badge/Offline-Free-green)

**A free, offline companion for Phantasy Star Online Episode I & II on GameCube.** Plan characters, raise MAGs, explore equipment and decide what to hunt — all in one Windows application. No account, ads or connection required.

[🇫🇷 Lire en français](README.fr.md) · [All 23 screenshots](screenshots/README.md) · [What's new](CHANGELOG.md) · [Report a bug or suggest a feature](https://github.com/PioneerPlanner/PioneerPlanner/issues/new/choose)

![PioneerPlanner dashboard — v1.0.0](screenshots/v1.0.0/01.png)

## What can you do?

| Module | Features |
|---|---|
| **Character manager** | Save multiple characters across all 12 classes and ten Section IDs; follow level, materials, MAG and Units, actual stats and target builds. Track remaining material budgets and stat caps. |
| **Build optimizer** | Plan towards a chosen level or level 200; set priorities, retain a MAG, constrain Units and compare up to four proposals. Review projected stats, materials to consume, wasted points and available slots. Export and attach a target to a character without replacing actual progress. |
| **MAG manager** | Encyclopedia with forms, feeding tables, evolution requirements and Photon Blasts; simulate individual feedings and changes of owner; plan routes with target stats, checkpoints, shopping list and estimated Meseta costs. Follow a feeding route, save MAG state and export results. |
| **Equipment encyclopedia** | Search names in English or French or by item code; browse weapons, armor, shields, Units, MAGs and consumables. Review rarity, stats, requirements, class compatibility, resistances, combinations and available acquisition references. |
| **Techniques** | Browse the 19 techniques, class level limits and disk availability by zone, difficulty and mode. Estimate damage with class/equipment bonuses and target resistances. Estimates are not verified GameCube damage values. |
| **Shops** | Search weapons, defensive equipment, items and technique disks; filter by character level, difficulty and Section ID as applicable. |
| **Monster encyclopedia** | Browse Episode I and II enemies, rare variants and bosses; inspect HP, EXP, combat stats, elemental resistances, weaknesses and drop references. |
| **Drop charts & collection** | Compare ten Section IDs, four difficulties and areas; look up an item’s sources, mark obtained items, monitor collection progress and maintain farming goals. |
| **Settings & local data** | French/English interface, local profiles, backups and exports; portable distribution with the .NET runtime included. |

## Explore the interface

The screenshots below show the v1.0.0 interface; small details have since been corrected in v1.0.1.

| Character sheet | Build optimizer |
|---|---|
| [![Character sheet](screenshots/v1.0.0/03.png)](screenshots/v1.0.0/03.png) | [![Optimizer](screenshots/v1.0.0/07.png)](screenshots/v1.0.0/07.png) |

| MAG feeding route | Item encyclopedia |
|---|---|
| [![MAG route](screenshots/v1.0.0/11.png)](screenshots/v1.0.0/11.png) | [![Equipment](screenshots/v1.0.0/15.png)](screenshots/v1.0.0/15.png) |

| Technique simulator | Drop chart |
|---|---|
| [![Techniques](screenshots/v1.0.0/19.png)](screenshots/v1.0.0/19.png) | [![Drops](screenshots/v1.0.0/12.png)](screenshots/v1.0.0/12.png) |

**[Explore all 23 screenshots, grouped by feature](screenshots/README.md)**

## Installation / update

1. Download the Windows x64 ZIP from [the latest release](https://github.com/PioneerPlanner/PioneerPlanner/releases/latest).
2. Before updating, close the application and back up the entire `%LOCALAPPDATA%\PioneerPlanner` folder, plus any separate MAG/build exports.
3. Extract the complete ZIP into a new folder. Keep `Data`, `Assets` and the DLLs beside `PioneerPlanner.exe`.
4. Run `PioneerPlanner.exe`. The .NET runtime is included; the program is unsigned. Windows SmartScreen may show a warning. Keep Windows security protections enabled.

All copies under the same Windows account share the same local profile directory. Do not copy the new program over a backup.

## Scope and limitations

- Designed for **GameCube Episode I & II**, not a general PSO version database.
- Technique damage is an estimate; some coefficients come from external reference models and have not been verified on GameCube. Manual inputs and observed damage remain useful.
- Some progression values, MAG bank/transfer rounding, drop rates and artwork remain unverified. Raw and uncertain rates are identified where possible. Hunting probabilities are not guaranteed outcomes or time estimates.
- MAG route and build searches are bounded; global optimality is not guaranteed. Verify results in game.

## Documentation and feedback

[Changelog](CHANGELOG.md) · [Roadmap](ROADMAP.md) · [Data sources](DATA-SOURCES.md) · [Credits](CREDITS.md) · [Legal](LEGAL-FR-EN.md) · [License](LICENSE.txt) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Build notes](BUILD.md) · [SHA-256 checksums](SHA256SUMS.txt)

Source is available for inspection under the project’s [source-available license](LICENSE.txt); it is not an open-source license. Game data and binary game artwork are excluded from the public source tree. The portable Windows package is the supported way to run the application.

Independent fan project. Not affiliated with or endorsed by SEGA, Sonic Team or Nintendo. All third-party rights remain with their respective owners; attribution does not establish redistribution permission.
