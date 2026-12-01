# Build instructions / Compilation

This review snapshot is based on the locally tested V17.1.1 / public 0.2.0-alpha. All C# and XAML are unchanged. Only the project file's icon inclusion is conditional in this snapshot. No game data or binary project artwork is included. The full application requires the reference data, obtained/provided lawfully, in `PioneerPlanner/Data` (see DATA-SOURCES.md). Without it, the application and regression tests cannot run normally. Do not substitute arbitrary or incomplete data.

Windows x64, .NET 10 SDK, PowerShell at solution root:

```powershell
dotnet build .\PioneerPlanner\PioneerPlanner.csproj -c Release
# Only after all required data is lawfully available:
dotnet run --project .\PioneerPlanner\Tests\Regression\PioneerPlanner.Regression.csproj -c Release -- "$PWD\PioneerPlanner\Data"
```

Expected: 37 groups pass. This snapshot was not compiled on Windows. Before distributing a self-contained binary, confirm the applicable redistribution rights described in DATA-SOURCES.md.
