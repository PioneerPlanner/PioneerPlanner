using System.Collections.Generic;

namespace PioneerPlanner.Models;

internal enum OptimizerMode { Standard, MaxStats, Custom }

internal sealed record MaterialAllocation(int Power = 0, int Defense = 0, int Mind = 0,
    int Evade = 0, int Luck = 0, int HP = 0, int TP = 0);

internal sealed record MaterialBudget(int CommonLimit, int CommonUsed, int CommonRemaining,
    int HpRemaining, int TpRemaining);

internal sealed record MaterialProjection(string Stat, int Natural, int ConsumedBonus,
    int PlannedBonus, int Raw, int Effective, int? Cap, int Excess);

// null = automatic choice by future solver; empty string = intentionally free slot.
internal sealed record OptimizerConstraints(OptimizerRequest Request, OptimizerMode Mode,
    MaterialAllocation Additional, bool KeepMag, IReadOnlyList<string?> UnitSlots, int? RequiredMagForm = null);
