namespace PioneerPlanner.Models;

// Stat allocation only: a feeding route must be verified separately.
internal sealed record OptimizerMag(int Def, int Pow, int Dex, int Mind);
internal sealed record MagProjection(string Stat, int Natural, int ConsumedBonus,
    int PlannedBonus, double MagBonus, double Raw, double Effective, int? Cap, double Excess);
