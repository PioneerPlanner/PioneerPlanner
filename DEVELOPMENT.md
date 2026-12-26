# Development notes / Notes de développement

PioneerPlanner v1.0.1 uses C# / WPF, `net10.0-windows`. The public repository is a source-review snapshot, not a fully buildable package: game-derived Data files and binary artwork are excluded. The tests are visible but some depend on the complete internal project and Windows.

Le dépôt public contient un instantané consultable du code et des tests, pas un paquet compilable complet. Les fichiers Data et illustrations binaires issus du jeu sont exclus. Les tests nécessitent notamment les ressources du projet interne et Windows.

- Preserve item and MAG identifiers, FR/EN strings, save compatibility and the separation between actual and projected progress.
- Run all five test suites in `PioneerPlanner/Tests` in the complete project, including Windows WPF tests. Keep personal profiles separate.
- Never commit private profiles, exports, build caches or unpublished game resources.
- Keep uncertain GameCube mechanics labeled, including estimated technique damage.

[Build notes](BUILD.md) · [Data sources](DATA-SOURCES.md) · [Legal](LEGAL-FR-EN.md) · [Roadmap](ROADMAP.md) · [Historical development notes](docs/archive/DEVELOPMENT-v0.3.0.md)

[Finishing audit summary / Synthèse de l’audit v1.0.1](docs/VALIDATION-v1.0.1.md)
