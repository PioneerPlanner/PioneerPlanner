namespace PioneerPlanner.Models;

internal sealed record OptimizerUnit(string Id, string Name, int Stat, int Amount);
internal sealed record UnitProjection(string Stat, int Natural, int ConsumedBonus,
    int PlannedBonus, double MagBonus, double UnitBonus, double Raw, double Effective,
    int? Cap, double Excess);
