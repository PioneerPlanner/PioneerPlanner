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
    internal sealed record ReviewState(bool DifferentCharacter, bool PastLevel, bool MagChanged,
        int[] Actual, int[] Target, MaterialBudget? CurrentBudget)
    {
        internal bool HasExcess => Actual.Where((value,i) => value > Target[i]).Any();
        internal bool NeedsReview => DifferentCharacter || PastLevel || MagChanged || HasExcess || CurrentBudget == null;
        internal int? ToUse(int i) => NeedsReview ? null : Target[i] - Actual[i];
    }

    internal static ReviewState Review(Character character, ComparedBuild entry)
    {
        var profile = OptimizerSetup.FromCharacter(character);
        OptimizerMaterials.TryBudget(profile,new(),out var current);
        return new(!MatchesCharacter(character,entry), character.Level > entry.Constraints.Request.TargetLevel,
            entry.Constraints.KeepMag && OptimizerMags.Saved(profile) != entry.Build.Mag,
            MaterialInference.Read(character),TargetMaterials(entry),current);
    }

    internal static bool NeedsReview(Character character, ComparedBuild entry) => Review(character,entry).NeedsReview;

    // Retain the user's constraints, never the old allocation or the old starting profile.
    internal static OptimizerConstraints Prepare(OptimizerProfile profile, ComparedBuild? goal)
    {
        var prior = goal?.Constraints;
        int target = prior?.Request.TargetLevel ?? 200;
        if (target < profile.Level) target = 200;
        var mode = prior?.Mode ?? OptimizerMode.Standard;
        return new(new(profile,target),mode,new(),
            prior?.KeepMag == true && OptimizerMags.Level(OptimizerMags.Saved(profile)) > 0,
            prior?.UnitSlots ?? OptimizerMaterials.DefaultSlots(mode),prior?.RequiredMagForm);
    }

    // Totals, in the same order as the Materials tab. Never count original consumption twice.
    internal static int[] TargetMaterials(ComparedBuild entry)
    {
        var p = entry.Constraints.Request.Profile; var a = entry.Build.Additional;
        return new[] { p.PowerMaterials+a.Power, p.MindMaterials+a.Mind, p.DefenseMaterials+a.Defense,
            p.EvadeMaterials+a.Evade, p.LuckMaterials+a.Luck, p.HpMaterials+a.HP, p.TpMaterials+a.TP };
    }
}
