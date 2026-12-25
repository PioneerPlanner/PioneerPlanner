using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void CombinationEncyclopediaTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var parts = en.Search(null, ItemSection.Other).Where(r => EncyclopediaBrowser.IsEnemyPartItem(r.Item)).ToArray();
        var materials = en.Search(null, ItemSection.Other).Where(r => EncyclopediaBrowser.IsCombinationMaterial(r.Item)).ToArray();
        ItemFact[] Facts(EncyclopediaBrowser browser, string id) => browser.Facts(browser.Search(id, ItemSection.Other).Single()).ToArray();
        string[] Values(EncyclopediaBrowser browser, string id, string key, bool french = false) =>
            Facts(browser, id).Where(f => f.Label == Loc.T(key, french)).Select(f => f.Value).ToArray();
        string Name(string id, bool french = false) => catalog.Find(id)!.Name(french).Trim();
        Run("Combinations: enemy part identities and quest conversion", () =>
        {
            Check(parts.Length == 20 && materials.Length == 13, "Item coverage");
            Check(parts.All(r => r.Id.StartsWith("030D") && Values(en, r.Id, "Combination.Result").Length == 1), "Part identity");
            foreach (var (part, output) in new[] { ("030D00", "001700"), ("030D05", "01021A"), ("030D0D", "008E00"), ("030D13", "00A100") })
                Check(Values(en, part, "Combination.Result").Single() == Name(output), "Conversion result " + part);
            foreach (var part in parts)
            {
                Check(Values(en, part.Id, "Combination.Notes").Single().Contains("Doc's Secret Plan"), "Quest note");
                Check(Facts(en, part.Id).Single(f => f.Label == Loc.T("Combination.Result", false)).Stat == "Positive", "Result color");
            }
        });
        Run("Combinations: local recipe coverage, canonical references and requirements", () =>
        {
            var recipes = materials.SelectMany(r => catalog.Equipment.MaterialRecipes(r.Id)).ToArray();
            Check(recipes.Length == 56 && recipes.Select(r => r.Result).Distinct().Count() == 28, "Recipe coverage");
            Check(recipes.All(r => catalog.Find(r.Base) is { Placeholder: false } && catalog.Find(r.Result) is { Placeholder: false }), "Unresolved recipe");
            var snow = catalog.Equipment.MaterialRecipes("030E27").Single(r => r.Result == "004501");
            Check(snow.Base == "004500" && snow.Grind == 9 && snow.Level == null, "Snow Queen requirement");
            var summit = catalog.Equipment.MaterialRecipes("030E08").Single(r => r.Base == "000A00");
            Check(summit.Result == "004F00" && summit.Level == 100 && summit.Grind == 55, "Summit Moon requirement");
            Check(catalog.Equipment.MaterialRecipes("030E04").Count == 3, "Syncesta chain");
            Check(Values(en, "030E27", "Combination.Recipe").Any(v => v.Contains(Name("004500") + " → " + Name("004501")) && v.Contains("+9")), "Recipe presentation");
            Check(Values(en, "030E01", "Combination.Availability").Single() == Loc.T("Combination.FlowNote", false), "Flow warning");
        });
        Run("Combinations: bilingual facts, unchanged counts and scope isolation", () =>
        {
            foreach (var (browser, french) in new[] { (fr, true), (en, false) })
            {
                Check(browser.Search(null, ItemSection.Other).Length == 120 && browser.Search(null, ItemSection.All).Length == 793, "Counts changed");
                foreach (var row in parts.Concat(materials))
                {
                    var facts = Facts(browser, row.Id);
                    Check(facts.All(f => !f.Label.StartsWith("Combination.") && !f.Value.StartsWith("Combination.")), "Untranslated combination");
                    Check(Values(browser, row.Id, "Combination.Method", french).Length == 1, "Missing method");
                }
                var amplifier = catalog.Find("030E16")!;
                Check(EncyclopediaBrowser.IsAmplifierItem(amplifier) && !EncyclopediaBrowser.IsCombinationMaterial(amplifier), "Amplifier subtype overlap");
                var amplifierRecipe = catalog.Equipment.MaterialRecipes(amplifier.Id).Single();
                Check(Values(browser, amplifier.Id, "Combination.Recipe", french).Single() ==
                    Name(amplifierRecipe.Base, french) + " → " + Name(amplifierRecipe.Result, french), "Amplifier recipe missing or incorrect");
                Check(Values(browser, "030E0B", "Combination.Recipe", french).Length == 0, "MAG cell duplicated");
            }
        });
        Run("Combinations: missing tables and unresolved result stay unknown", () =>
        {
            using var sample = JsonDocument.Parse("""
                {"schema_version":1,"items":{"030D00":{"category":"tool","text_id":1,"name":{"en":"Test part","fr":"Partie test"},"parameters":{},"placeholder_name":false},"030E04":{"category":"tool","text_id":2,"name":{"en":"Test material","fr":"Matériau test"},"parameters":{},"placeholder_name":false}}}
                """);
            var small = new EncyclopediaBrowser(EncyclopediaCatalog.Parse(sample.RootElement), false);
            var unknown = Loc.T("Weapon.Unknown", false);
            Check(Values(small, "030D00", "Combination.Result").Single() == unknown, "Missing result invented");
            Check(Values(small, "030E04", "Combination.Recipe").Single() == unknown, "Missing recipe invented");
        });
    }
}
