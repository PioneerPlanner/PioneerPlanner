using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PioneerPlanner.Services;

internal sealed partial class EncyclopediaBrowser
{
    // Enemy-part conversion is a quest operation, not an ItemCombinations row.
    // Exact catalog IDs, with quest method and sample results checked against GC Plus references.
    private static readonly IReadOnlyDictionary<string, string> EnemyPartResults = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["030D00"] = "001700", ["030D01"] = "001800", ["030D02"] = "001900",
        ["030D03"] = "001A00", ["030D04"] = "001B00", ["030D05"] = "01021A",
        ["030D06"] = "006200", ["030D07"] = "006000", ["030D08"] = "005300",
        ["030D09"] = "005400", ["030D0A"] = "006700", ["030D0B"] = "004D00",
        ["030D0C"] = "009100", ["030D0D"] = "008E00", ["030D0E"] = "00A000",
        ["030D0F"] = "00A200", ["030D10"] = "00A201", ["030D11"] = "00A202",
        ["030D12"] = "009600", ["030D13"] = "00A100"
    };
    internal static bool IsEnemyPartItem(EncyclopediaItem item) => item.Category == "tool" && EnemyPartResults.ContainsKey(item.Id);
    internal static bool IsCombinationMaterial(EncyclopediaItem item) => item.Category == "tool" && item.Id is
        "030E00" or "030E01" or "030E02" or "030E03" or "030E04" or "030E05" or "030E06" or
        "030E07" or "030E08" or "030E09" or "030E0A" or "030E0C" or "030E27";

    // Preserve the plain-text fact and its requirements; carry exact target IDs
    // separately so localized or duplicate names never determine navigation.
    private ItemFact LinkedCombination(string key, string firstId, string? secondId = null,
        string separator = " → ", string suffix = "", string? stat = null)
    {
        var first = _catalog.Find(firstId);
        var second = secondId == null ? null : _catalog.Find(secondId);
        if (first == null || first.Placeholder || (secondId != null && (second == null || second.Placeholder)))
            return new(T(key), Unknown);
        string a = first.Name(_french).Trim(), b = second?.Name(_french).Trim() ?? "";
        return new ItemFact(T(key), a + (second == null ? "" : separator + b) + suffix, stat)
        {
            FirstLink = new(0, a.Length, first.Id),
            SecondLink = second == null ? null : new(a.Length + separator.Length, b.Length, second.Id)
        };
    }

    private ILookup<string, (string Material, EquipmentTables.MaterialRecipe Recipe)>? _resultRecipes;

    private void AddResultCombinationFacts(List<ItemFact> facts, EncyclopediaItem item)
    {
        _resultRecipes ??= _catalog.All.Where(m => !m.Placeholder && IsCombinationMaterial(m))
            .SelectMany(m => _catalog.Equipment.MaterialRecipes(m.Id).Select(r => (Material: m.Id, Recipe: r)))
            .Where(x => _catalog.Find(x.Recipe.Base) is { Placeholder: false } &&
                        _catalog.Find(x.Recipe.Result) is { Placeholder: false })
            .ToLookup(x => x.Recipe.Result, StringComparer.Ordinal);
        var recipes = _resultRecipes[item.Id];
        string F(string key, int value) => string.Format(CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US"), T(key), value);
        foreach (var (material, recipe) in recipes)
        {
            var lines = new List<string>();
            if (recipe.Level is int level) lines.Add(F("Combination.Level", level));
            if (recipe.Grind is int grind) lines.Add(F("Combination.Grind", grind));
            if (lines.Count == 0) lines.Add(T("Combination.NoExtra"));
            if (material == "030E01") lines.Add(T("Combination.FlowNote"));
            if (material is "030E00" or "030E03" or "030E05" or "030E06" or "030E07" or "030E27") lines.Add(T("Combination.OnlineNote"));
            facts.Add(LinkedCombination("Combination.CreatedFrom", recipe.Base, material,
                separator: " + ", suffix: "\n" + string.Join("\n", lines)));
        }
        if (recipes.Any()) facts.Add(new(T("Combination.Notes"), T("Combination.EquipNote")));
    }

    private void AddCombinationFacts(List<ItemFact> facts, EncyclopediaItem item)
    {
        string? Name(string id) => _catalog.Find(id) is { Placeholder: false } found ? found.Name(_french).Trim() : null;
        void Add(string key, string value, string? color = null) => facts.Add(new(T(key), value, color));
        string F(string key, int value) => string.Format(CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US"), T(key), value);
        if (EnemyPartResults.TryGetValue(item.Id, out var output))
        {
            var name = Name(output);
            facts.Add(LinkedCombination("Combination.Result", output, stat: name == null ? null : "Positive"));
            Add("Combination.Method", T("Combination.Montague"));
            Add("Combination.Notes", T("Combination.QuestNote"));
            return;
        }
        if (!IsCombinationMaterial(item)) return;
        Add("Combination.Method", T("Combination.UseEquipped"));
        if (item.Id == "030E01") Add("Combination.Availability", T("Combination.FlowNote"));
        if (item.Id is "030E00" or "030E03" or "030E05" or "030E06" or "030E07" or "030E27") Add("Combination.Availability", T("Combination.OnlineNote"));
        var recipes = _catalog.Equipment.MaterialRecipes(item.Id);
        if (recipes.Count == 0) Add("Combination.Recipe", Unknown);
        foreach (var recipe in recipes)
        {
            var basis = Name(recipe.Base);
            var result = Name(recipe.Result);
            // Missing identities cannot be interpreted as a known valid recipe.
            if (basis == null || result == null)
            {
                Add("Combination.Recipe", Unknown);
                continue;
            }
            var lines = new List<string>();
            if (recipe.Level is int level) lines.Add(F("Combination.Level", level));
            if (recipe.Grind is int grind) lines.Add(F("Combination.Grind", grind));
            if (recipe.Level == null && recipe.Grind == null) lines.Add(T("Combination.NoExtra"));
            facts.Add(LinkedCombination("Combination.Recipe", recipe.Base, recipe.Result, suffix: "\n" + string.Join("\n", lines)));
        }
        Add("Combination.Notes", T("Combination.EquipNote"));
    }
}
