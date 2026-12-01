using System;
using System.Linq;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Input construction only. Stat calculations and build search will be added separately.
internal static class OptimizerSetup
{
    internal static OptimizerProfile FromCharacter(Character character) => new(
        character.Id, character.Name, character.ClassName, character.SectionId, character.Level,
        character.PowerMaterials, character.DefenseMaterials, character.MindMaterials,
        character.EvadeMaterials, character.LuckMaterials, character.HpMaterials, character.TpMaterials,
        character.MagDef, character.MagPow, character.MagDex, character.MagMind,
        Array.AsReadOnly((character.UnitIds ?? Array.Empty<string>()).Select(id => id ?? "").ToArray()));

    internal static OptimizerProfile Manual(string className, string sectionId, int level) => new(
        null, "", className, sectionId, level, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        Array.AsReadOnly(new string[] { "", "", "", "" }));

    internal static OptimizerInputError Validate(OptimizerRequest request)
    {
        if (!GameConstants.Classes.Contains(request.Profile.ClassName)) return OptimizerInputError.UnknownClass;
        if (!GameConstants.Sections.Contains(request.Profile.SectionId)) return OptimizerInputError.UnknownSection;
        if (request.Profile.Level is < 1 or > 200) return OptimizerInputError.InvalidCurrentLevel;
        if (request.TargetLevel is < 1 or > 200) return OptimizerInputError.InvalidTargetLevel;
        if (request.TargetLevel < request.Profile.Level) return OptimizerInputError.TargetBelowCurrent;
        return OptimizerInputError.None;
    }
}
