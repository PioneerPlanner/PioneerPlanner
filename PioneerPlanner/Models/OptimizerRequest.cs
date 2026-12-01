using System;
using System.Collections.Generic;

namespace PioneerPlanner.Models;

// Snapshot of the existing character. No reference to a mutable Character is retained.
internal sealed record OptimizerProfile(
    Guid? CharacterId, string Name, string ClassName, string SectionId, int Level,
    int PowerMaterials, int DefenseMaterials, int MindMaterials, int EvadeMaterials,
    int LuckMaterials, int HpMaterials, int TpMaterials,
    int MagDef, int MagPow, int MagDex, int MagMind, IReadOnlyList<string> UnitIds);

internal sealed record OptimizerRequest(OptimizerProfile Profile, int TargetLevel);

internal enum OptimizerInputError
{
    None, UnknownClass, UnknownSection, InvalidCurrentLevel, InvalidTargetLevel, TargetBelowCurrent
}
