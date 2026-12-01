using System;
using System.Linq;
using System.IO;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// A build is a goal, not a record of items already acquired or materials consumed.
internal static class CharacterBuildPlan
{
    internal static bool MatchesCharacter(Character character, ComparedBuild entry)
    {
        var p = entry.Constraints.Request.Profile;
        return p.CharacterId == character.Id && p.ClassName == character.ClassName && p.SectionId == character.SectionId;
    }

    internal static bool CanAttach(Character character, ComparedBuild entry) => MatchesCharacter(character, entry) &&
        OptimizerComparison.SameRequest(entry.Constraints.Request,
            new OptimizerRequest(OptimizerSetup.FromCharacter(character), entry.Constraints.Request.TargetLevel));

    internal static bool TryAttach(Character character, ComparedBuild entry)
    {
        if (!CanAttach(character, entry)) return false;
        character.TargetBuild = OptimizerBuildFiles.Serialize(entry);
        return true;
    }

    // A goal remains useful as progress is recorded, unless actual irreversible
    // consumption exceeds the target, the target level is passed, or a locked Mag changed.
    internal static bool NeedsReview(Character character, ComparedBuild entry) =>
        !MatchesCharacter(character, entry) ||
        character.Level > entry.Constraints.Request.TargetLevel ||
        MaterialInference.Read(character).Zip(TargetMaterials(entry), (actual, target) => actual > target).Any(x => x) ||
        (entry.Constraints.KeepMag && OptimizerMags.Saved(OptimizerSetup.FromCharacter(character)) != entry.Build.Mag);

    // Totals, in the same order as the Materials tab. Never count original consumption twice.
    internal static int[] TargetMaterials(ComparedBuild entry)
    {
        var p = entry.Constraints.Request.Profile; var a = entry.Build.Additional;
        return new[] { p.PowerMaterials+a.Power, p.MindMaterials+a.Mind, p.DefenseMaterials+a.Defense,
            p.EvadeMaterials+a.Evade, p.LuckMaterials+a.Luck, p.HpMaterials+a.HP, p.TpMaterials+a.TP };
    }
}
