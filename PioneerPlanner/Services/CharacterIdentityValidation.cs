using System;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

internal static class CharacterIdentityValidation
{
    // Do not reject or silently repair existing legacy profiles when only unrelated fields change.
    internal static void RequireChange(Character before, Character after)
    {
        bool classChanged = before.ClassName != after.ClassName;
        bool sectionChanged = before.SectionId != after.SectionId;
        if (classChanged && !OptimizerMaterials.TryBudget(OptimizerSetup.FromCharacter(after), new(), out _))
            throw new InvalidOperationException(Loc.F("Character.ChangeBudget", MaterialInference.CommonLimit(after.ClassName)));
        if ((classChanged || sectionChanged) && (!string.IsNullOrWhiteSpace(before.TargetBuild) || !string.IsNullOrWhiteSpace(after.TargetBuild)))
            throw new InvalidOperationException(Loc.T("Character.ChangeGoal"));
    }
}
