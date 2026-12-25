using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void AmplifierEncyclopediaTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var amplifiers = en.Search(null, ItemSection.Other).Where(r => EncyclopediaBrowser.IsAmplifierItem(r.Item)).ToArray();
        var barriers = new[] { ("01024A", 2), ("01024B", 2), ("01024C", 4), ("01024D", 4), ("01024E", 4) };
        string[] Values(EncyclopediaBrowser browser, string id, ItemSection section, string key, bool french = false) =>
            browser.Facts(browser.Search(id, section).Single()).Where(f => f.Label == Loc.T(key, french)).Select(f => f.Value).ToArray();
        string Name(string id, bool french = false) => catalog.Find(id)!.Name(french).Trim();
        Run("Amplifiers: 16 identities, exact and reciprocal GC recipes", () =>
        {
            Check(amplifiers.Length == 16 && !EncyclopediaBrowser.IsAmplifierItem(catalog.Find("030E09")!), "Amplifier coverage");
            Check(amplifiers.All(r => !EncyclopediaBrowser.IsCombinationMaterial(r.Item) && !EncyclopediaBrowser.IsMagCellItem(r.Item)), "Subtype overlap");
            var recipes = amplifiers.SelectMany(r => catalog.Equipment.MaterialRecipes(r.Id)).ToArray();
            Check(recipes.Length == 16 && recipes.Select(r => r.Result).Distinct().Count() == 16, "Recipe coverage");
            foreach (var amplifier in amplifiers)
            {
                var recipe = catalog.Equipment.MaterialRecipes(amplifier.Id).Single();
                Check(catalog.Equipment.MergeRecipe(recipe.Result) == (recipe.Base, amplifier.Id), "Reverse recipe mismatch");
                Check(recipe.Level == null && recipe.Grind == null, "Unexpected threshold");
                Check(Values(en, amplifier.Id, ItemSection.Other, "Combination.Recipe").Single() == Name(recipe.Base) + " → " + Name(recipe.Result), "Displayed recipe");
            }
            foreach (var (id, basis, output) in new[] { ("030E16", "01024A", "01023A"), ("030E19", "01024B", "01023D"), ("030E1C", "01024C", "010240"), ("030E24", "01024D", "010245"), ("030E25", "01024E", "010249") })
            {
                var recipe = catalog.Equipment.MaterialRecipes(id).Single();
                Check(recipe.Base == basis && recipe.Result == output, "Known recipe " + id);
            }
        });
        Run("Amplifiers: all five barrier projections", () =>
        {
            foreach (var (id, expected) in barriers)
            {
                var facts = Values(en, id, ItemSection.Shield, "Amplifier.PossibleMerge");
                Check(facts.Length == expected && facts.Distinct().Count() == expected, "Barrier recipe count " + id);
                Check(Values(en, id, ItemSection.Shield, "Amplifier.Incomplete").Length == 0, "Complete barrier marked unknown");
                foreach (var amplifier in amplifiers)
                {
                    var recipe = catalog.Equipment.MaterialRecipes(amplifier.Id).Single();
                    Check(facts.Contains(Name(amplifier.Id) + " → " + Name(recipe.Result)) == (recipe.Base == id), "Wrong barrier relationship");
                }
            }
            Check(Values(en, "01023A", ItemSection.Shield, "Amplifier.PossibleMerge").Length == 0, "Result shown as a base barrier");
        });
        Run("Amplifiers: bilingual facts and unchanged browsing scope", () =>
        {
            foreach (var (browser, french) in new[] { (en, false), (fr, true) })
            {
                Check(browser.Search(null, ItemSection.Other).Length == 120 && browser.Search(null, ItemSection.All).Length == 793, "Catalog counts changed");
                foreach (var amplifier in amplifiers)
                {
                    var recipe = catalog.Equipment.MaterialRecipes(amplifier.Id).Single();
                    Check(Values(browser, amplifier.Id, ItemSection.Other, "Items.Subtype", french).Single() == Loc.T("Amplifier.Subtype", french), "Subtype missing");
                    Check(Values(browser, amplifier.Id, ItemSection.Other, "Combination.Recipe", french).Single() == Name(recipe.Base, french) + " → " + Name(recipe.Result, french), "Localized names");
                    Check(Values(browser, amplifier.Id, ItemSection.Other, "Combination.Method", french).Single() == Loc.T("Amplifier.Use", french), "Localized method");
                }
                Check(Loc.T("Amplifier.Use", french) != "Amplifier.Use" && Loc.T("Amplifier.PossibleMerge", french) != "Amplifier.PossibleMerge", "Missing localization");
            }
        });
        Run("Amplifiers: missing companion data stays unknown", () =>
        {
            using var sample = JsonDocument.Parse("""
                {"schema_version":1,"items":{"030E16":{"category":"tool","text_id":1,"name":{"en":"Test amplifier","fr":"Amplificateur test"},"parameters":{},"placeholder_name":false}}}
                """);
            var small = new EncyclopediaBrowser(EncyclopediaCatalog.Parse(sample.RootElement), false);
            Check(Values(small, "030E16", ItemSection.Other, "Combination.Recipe").Single() == Loc.T("Weapon.Unknown", false), "Invented recipe");
        });
    }
}
