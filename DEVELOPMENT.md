# Development notes (local working reference)

## Baseline
- Internal V17.1.1 / public `0.2.0-alpha`, from the locally tested archive.
- Windows desktop C# / WPF, `net10.0-windows`. Solution: `PioneerPlanner.slnx`; project: `PioneerPlanner/PioneerPlanner.csproj`.
- Keep EN/FR resource keys synchronized in `Localization/Loc.cs`. First launch follows Windows UI culture, with English fallback. Do not overwrite saved preferences.
- Application version is read from assembly informational metadata, set in the project file.

## Architecture
- `Models/`: character, saved MAG and optimizer input models.
- `Services/`: game data, character persistence, material inference, MAG simulation and route planning, optimizer constraints/search/projection and build files.
- `Views/`: WPF character sheets, MAG manager, optimizer, comparison and settings. `MainWindow` handles dashboard/roster navigation; `Themes/` shared styles.
- `Data/`: game-derived tables plus recipe catalog. IDs and original naming are stable across tools. Do not replace these files without source review and regression tests.
- `Tests/Regression/`: console runner referencing the real WPF application assembly. 37 registered groups; `Tests/` contains additional validation notes.

## Invariants
- Never silently reassign consumed materials or change saved actual character state when setting a target build.
- Keep actual, projected, and capped stats separate. Natural HP/TP level-200 references are not hard limits for Unit bonuses. Androids do not have MST/TP.
- Preserve locked MAG/Unit constraints, allowed foods, Photon Blast order/constraints, exact target stats and transfer restrictions. Replay a returned route with the simulator. Search failure is not proof of impossibility.
- Maintain compact interfaces, Section ID colors/icons, readable text and both localizations. Prefer incremental changes and explicit regression cases.
- Existing save formats and user language settings should survive upgrades. Character saves live in `%LOCALAPPDATA%\PioneerPlanner\Saves`.

## Known technical debt
- `drops.json` contains hex literals (not strict JSON); do not use it as-is in `JsonDocument.Parse`. `drops_standard.json` parses as strict JSON. Verify mapping and rates before exposing drops.
- Intermediate natural ATA still requires console verification. Heuristic optimizer and bounded MAG search do not guarantee a global optimum.
- The application source is public under the source-available LICENSE; game-data and artwork redistribution rights remain to be established (see DATA-SOURCES.md). Do not interpret free use as open source.

## Build and regression (Windows, .NET 10 SDK)
Run in solution root:

```powershell
dotnet build .\PioneerPlanner\PioneerPlanner.csproj -c Release
dotnet run --project .\PioneerPlanner\Tests\Regression\PioneerPlanner.Regression.csproj -c Release -- "$PWD\PioneerPlanner\Data"
```

Expect 37 passed groups, zero failed. Review UI manually on Windows, including French and English. Run a fresh-install smoke test using an isolated Windows user or a backed-up save directory; do not delete real saves.

## Git workflow proposal
- `main`: public application source and release documentation. Keep existing rights notices and release history; do not commit omitted game data or artwork without confirming applicable rights.
- Use a private working repository for full source if the code is to remain private. A branch of a public repository is public too.
- If source publication is approved and data rights reviewed, use `develop` for staged changes and `main` for verified releases; commit each tested change with its internal milestone. Tag public versions independently (`v0.2.0-alpha`, etc.).
