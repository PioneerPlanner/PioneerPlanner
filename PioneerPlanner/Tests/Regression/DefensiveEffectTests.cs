using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void DefensiveEffectTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var armor = en.Search(null, ItemSection.Armor);
        var shields = en.Search(null, ItemSection.Shield);
        DefensiveEffects E(string id) => new(catalog.Find(id)!, catalog.Equipment);
        Run("Defensive effects: local primary bonuses and uncertainty", () =>
        {
            Check(E("01011E").Bonuses.SequenceEqual(new[] { ("ATP", 35) }), "D-Parts 1.01");
            Check(E("01011F").Bonuses.SequenceEqual(new[] { ("ATP", 10) }) && E("01011F").Partial, "D-Parts 2.10 secondary bonus must remain uncertain");
            Check(E("010124").Bonuses.SequenceEqual(new[] { ("ATA", -10) }), "Graviton Plate");
            Check(E("010218").Bonuses.SequenceEqual(new[] { ("ATA", 15) }), "S-Parts");
            Check(E("01022B").Bonuses.SequenceEqual(new[] { ("ATP", 35) }), "Kasami Bracer");
            Check(E("010227").Bonuses.Count == 0 && E("010227").Partial, "Grouped Red Ring bonus must not be invented");
            Check(E("01021B").Bonuses.Count == 0 && E("01021B").Partial, "Missing Force Wall amount");
            Check(E("010100").Bonuses.Count == 0 && !E("010100").Partial, "Normal frame");
            using var empty = JsonDocument.Parse("{}");
            var unknown = new DefensiveEffects(new EncyclopediaItem("0101FF", "armor", 0, "Test", "Test", false, empty.RootElement), new EquipmentTables());
            Check(unknown.Partial && unknown.Bonuses.Count == 0 && unknown.Techniques.Count == 0, "Missing data must not fabricate effects");
        });
        Run("Defensive effects: Merge damage, support range and combinations", () =>
        {
            var merges = shields.Where(r => r.Shield!.Effects.IsMerge).ToArray();
            Check(merges.Length == 16, "Merge count");
            Check(merges.Count(r => r.Shield!.Effects.Techniques.Any(t => t.Range)) == 4, "Support Merges");
            Check(E("01023A").Techniques.SequenceEqual(new[] { (15, 100, true) }), "Resta range");
            Check(E("01023B").Techniques.SequenceEqual(new[] { (16, 100, true) }), "Anti range");
            Check(E("01023C").Techniques.SequenceEqual(new[] { (13, 100, true) }), "Shifta range");
            Check(E("01023D").Techniques.SequenceEqual(new[] { (10, 100, true) }), "Deband range");
            Check(E("01023E").Techniques.SequenceEqual(new[] { (0, 30, false) }), "Foie damage");
            Check(E("010241").Techniques.SequenceEqual(new[] { (0, 20, false), (1, 20, false), (2, 20, false) }), "Red Merge damage");
            Check(merges.All(r => catalog.Equipment.MergeRecipe(r.Id) is { } recipe && catalog.Find(recipe.Base) != null && catalog.Find(recipe.Material) != null), "Merge recipe resolution");
            Check(catalog.Equipment.MergeRecipe("01023C") == ("01024B", "030E18"), "Assist Barrier recipe");
            Check(new EquipmentTables().MergeRecipe("01023C") == null, "Missing recipes");
        });
        Run("Defensive effects: documented specials and exact set identities", () =>
        {
            Check(E("010133").EffectKey == "Paralysis" && E("010216").EffectKey == "Poison", "Status protection");
            Check(E("010131").EffectKey == "TpDrain" && E("01012B").EffectKey == "HpDrain", "Drain effects");
            Check(E("010221").EffectKey == "Proto" && E("010222").EffectKey == "BlockHp" && E("010223").EffectKey == "BlockHpTp", "Regeneration gear distinction");
            Check(E("010126").SetCodes.SequenceEqual(new[] { "000205", "010126", "010224" }), "Flowen exact model");
            Check(E("010225").SetCodes.SequenceEqual(new[] { "000606", "010127", "010225" }), "Custom exact model");
            Check(E("010226").SetCodes.SequenceEqual(new[] { "000105", "010128", "010226" }), "DB exact model");
            Check(E("01021A").DoubleSet && E("01021A").SetCodes.SequenceEqual(new[] { "001A00", "01021A" }), "Delsaber set");
            Check(armor.Concat(shields).All(r => E(r.Id).SetCodes.All(id => catalog.Find(id) is { Placeholder: false })), "Set references resolved");
        });
        Run("Defensive effects: bilingual facts, colors, isolation and inherited base", () =>
        {
            foreach (var (browser, french) in new[] { (en, false), (fr, true) })
            {
                var merge = browser.Facts(browser.Search("010241", ItemSection.Shield).Single());
                Check(merge.Count(f => f.Label == Loc.T("Weapon.Tech", french) && f.Stat == "Positive") == 3, "Red Merge techniques and positive color");
                Check(merge.Any(f => f.Label == Loc.T("Defense.BaseDfp", french) && f.Value == "2") && merge.Any(f => f.Label == Loc.T("Defense.BaseEvp", french) && f.Value == "25"), "Merge base stats");
                Check(merge.Any(f => f.Label == Loc.T("Defense.Recipe", french) && f.Value.Contains("RED BARRIER")), "Combination fact");
                Check(merge.Any(f => f.Value == Loc.T("Defense.Inherited", french)), "Inherited range note");
                var graviton = browser.Facts(browser.Search("010124", ItemSection.Armor).Single());
                Check(graviton.Any(f => f.Value == "ATA -10" && f.Stat == "Negative"), "Negative bonus color");
                var kasami = browser.Facts(browser.Search("01022B", ItemSection.Shield).Single());
                Check(kasami.Any(f => f.Value == "ATP +35" && f.Stat == "Positive"), "Positive shield bonus color");
                Check(kasami.Any(f => f.Label == Loc.T("Armor.Dfp", french) && f.Stat == "DFP"), "Base defense color unchanged");
                var dparts = browser.Facts(browser.Search("01011E", ItemSection.Armor).Single());
                Check(dparts.Any(f => f.Value == "ATP +35" && f.Stat == "Positive"), "Positive armor bonus color");
                var wok = browser.Facts(browser.Search("003700", ItemSection.Weapon).Single());
                Check(wok.Any(f => f.Label == "DFP" && f.Value == "+30" && f.Stat == "Positive"), "Positive weapon bonus color");
                Check(wok.Any(f => f.Label == "ATP (min – max)" && f.Stat == "ATP"), "Base ATP color unchanged");
                var set = browser.Facts(browser.Search("01021A", ItemSection.Shield).Single());
                Check(set.Any(f => f.Label == Loc.T("Defense.Set", french) && f.Value.Contains("001A00")), "Set fact");
                Check(!merge.Concat(graviton).Concat(set).Any(f => f.Label.StartsWith("Defense.") || f.Value.StartsWith("Defense.")), "Localization keys leaked");
                Check(browser.Search(null, ItemSection.All).Length == 793, "Catalog count changed");
                Check(browser.Search(null, ItemSection.Weapon).Length == 305, "Weapon count changed");
            }
        });
    }
}
