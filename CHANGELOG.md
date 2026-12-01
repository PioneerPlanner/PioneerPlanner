# Changelog / Historique des versions

## v0.2.0-alpha (in preparation)

### Added
- Full MAG manager: evolution browser, feeding simulator, feeding tables, Photon Blasts, saved MAGs and selected cell evolutions.
- MAG planner with 1,962 reference recipes, custom target search, rare-form requirements, owner transfers and feeding reports.
- Automatic character build optimizer for all 12 classes: materials, MAG and Unit constraints, stat priorities and long-term level projections.
- Compare up to four builds, save/load .ppbuild files, export text reports and attach a target build to a saved character.
- Dedicated My Characters page with search, class filters, sorting and progress indicators; home dashboard.
- English localization and automatic Windows UI language selection, with manual override.
- 37 regression test groups in the development project, covering simulation, recipe replay, progression, optimization and persistence.

### Improved / fixed
- Character progression references, material inference and over-cap accounting; HP/TP level-200 references.
- Preservation of consumed materials and locked resources; separate actual progress and target allocations.
- Practical feeding-route ranking, low-DEF searches and late rare-MAG transfers; exact replay checks.
- More compact character sheets, Section ID colors and icons, cancellation and clearer route/target warnings.
- Version label reads project metadata automatically.

### Known limitations
- Alpha release: some progression values require further console verification; searches are bounded and not globally optimal.
- No complete weapon/armor or special Unit effect simulation, no automatic cell-based MAG routes.
- Item encyclopedia, drop tables, bestiary, shops, Tekker and farming objectives remain planned.

## v0.1.0-alpha

First public release: multiple characters, class/Section ID/level selection, automatic stats and caps, material tracking and inference, manual MAG stat simulation, four Unit slots, local character saves, French interface. Advanced MAG management was not available; some progression values and Unit effects were provisional.
