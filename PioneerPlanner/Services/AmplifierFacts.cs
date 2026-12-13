using System;
using System.Collections.Generic;
using System.Linq;

namespace PioneerPlanner.Services;

internal sealed partial class EncyclopediaBrowser
{
    // Exact GameCube amplifier identities, not the similarly named Star Amplifier.
    private static readonly string[] AmplifierIds = Enumerable.Range(0x16, 16)
        .Select(n => "030E" + n.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    private static readonly string[] BarrierIds = { "01024A", "01024B", "01024C", "01024D", "01024E" };
    internal static bool IsAmplifierItem(EncyclopediaItem item) => item.Category == "tool" &&
        AmplifierIds.Contains(item.Id, StringComparer.Ordinal);

    // Confirm a unique, exact recipe using the same reverse lookup as shield facts.
    // Neither a missing row nor an ambiguous/restricted row is a confirmed combination.
    private EquipmentTables.MaterialRecipe? AmplifierRecipe(string id)
    {
        var recipes = _catalog.Equipment.MaterialRecipes(id);
        if (recipes.Count != 1) return null;
        var recipe = recipes[0];
        if (!BarrierIds.Contains(recipe.Base, StringComparer.Ordinal) || recipe.Level.HasValue || recipe.Grind.HasValue ||
            _catalog.Find(id) is not { Placeholder: false, Category: "tool" } ||
            _catalog.Find(recipe.Base) is not { Placeholder: false, Category: "shield" } ||
            _catalog.Find(recipe.Result) is not { Placeholder: false, Category: "shield" } ||
            _catalog.Equipment.MergeRecipe(recipe.Result) is not { } reverse ||
            reverse.Base != recipe.Base || reverse.Material != id) return null;
        return recipe;
    }

    private void AddAmplifierFacts(List<ItemFact> facts, EncyclopediaItem item)
    {
        facts.Add(new(T("Combination.Method"), T("Amplifier.Use")));
        var recipe = AmplifierRecipe(item.Id);
        if (recipe == null)
        {
            facts.Add(new(T("Combination.Recipe"), Unknown));
            return;
        }
        facts.Add(LinkedCombination("Combination.Recipe", recipe.Base, recipe.Result));
        facts.Add(new(T("Combination.Notes"), T("Amplifier.EquipNote")));
    }

    private void AddBarrierAmplifierFacts(List<ItemFact> facts, EncyclopediaItem item)
    {
        if (!BarrierIds.Contains(item.Id, StringComparer.Ordinal)) return;
        var count = 0;
        foreach (var id in AmplifierIds)
        {
            var recipe = AmplifierRecipe(id);
            if (recipe == null || recipe.Base != item.Id) continue;
            facts.Add(LinkedCombination("Amplifier.PossibleMerge", id, recipe.Result));
            count++;
        }
        // Expected counts are only a completeness check, not a way to invent recipes.
        int expected = item.Id is "01024A" or "01024B" ? 2 : 4;
        if (count != expected) facts.Add(new(T("Amplifier.Incomplete"), Unknown));
        if (count > 0) facts.Add(new(T("Amplifier.MergeMethod"), T("Amplifier.Use")));
    }
}
