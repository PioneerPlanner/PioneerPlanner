using System;
using System.IO;
using System.Linq;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void ItemFamilyTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var sections = new[] { ItemSection.Mag, ItemSection.Consumable, ItemSection.Other };
        Run("Item families: complete, disjoint and counted in both languages", () =>
        {
            foreach (var browser in new[] { en, fr })
            foreach (var section in sections)
            {
                var root = browser.Categories.Single(c => c.Section == section);
                var all = browser.Search(null, section);
                var groups = browser.ItemFamilies(section);
                Check(root.IsExpandableRoot && !root.IsFamily, "Root behavior");
                Check(groups.Count > 1 && groups.All(g => g.IsFamily && !g.IsExpandableRoot && g.Count > 0), "Invalid child");
                Check(groups.Sum(g => g.Count) == all.Length && root.Count == all.Length, "Count mismatch");
                var partition = groups.SelectMany(g => browser.Search(null, section, itemFamily: g.ItemFamily)).ToArray();
                Check(partition.Length == all.Length && partition.Select(r => r.Id).Distinct().Count() == all.Length, "Duplicate or missing ID");
                foreach (var group in groups)
                    Check(browser.Search(null, section, itemFamily: group.ItemFamily).Length == group.Count, "Child count");
            }
        });
        Run("Item families: known GameCube identities and counts", () =>
        {
            foreach (var (section, family, count, id) in new[] {
                (ItemSection.Consumable, "Items.Recovery", 11, "030000"),
                (ItemSection.Consumable, "Items.TechDisk", 19, "030200"),
                (ItemSection.Consumable, "Items.Grinder", 3, "030A00"),
                (ItemSection.Consumable, "Items.Material", 7, "030B00"),
                (ItemSection.Consumable, "Items.Utility", 3, "030700"),
                (ItemSection.Consumable, "Items.SlotUpgrade", 1, "030F00"),
                (ItemSection.Other, "Items.Cell", 17, "030C00"),
                (ItemSection.Other, "Items.EnemyPart", 20, "030D00"),
                (ItemSection.Other, "Combination.Subtype", 13, "030E09"),
                (ItemSection.Other, "Amplifier.Subtype", 16, "030E16"),
                (ItemSection.Other, "Items.MusicDisk", 7, "031600") })
            {
                Check(en.ItemFamilies(section).Single(c => c.ItemFamily == family).Count == count, "Unexpected count " + family);
                Check(en.Search(id, section, itemFamily: family).Any(r => r.Id == id), "Wrong family for " + id);
            }
            Check(en.Search("0200", ItemSection.Mag, itemFamily: "Mag.InitialMag").Any(r => r.Id == "0200"), "Initial MAG missing");
        });
        Run("Item families: search, selection and section isolation", () =>
        {
            Check(en.Search("030E16", ItemSection.Other, itemFamily: "Items.Cell").Length == 0, "Wrong exact ID passed filter");
            Check(fr.Search("Monomate", ItemSection.Consumable, itemFamily: "Items.Recovery").Any(r => r.Id == "030000"), "Bilingual search with family");
            Check(en.Search(null, ItemSection.All, itemFamily: "Items.Cell").Length == 793, "Family leaked into all items");
            Check(en.Search(null, ItemSection.Other).Length == 120, "Root count changed");
            var results = en.Search(null, ItemSection.Other, itemFamily: "Amplifier.Subtype");
            Check(EncyclopediaBrowser.Select(results, "030C00", null)?.Id == results[0].Id, "Stale selection");
            Check(EncyclopediaBrowser.Select(results, null, "030E16")?.Id == "030E16", "Exact selection");
        });
        Run("Item families: bilingual keys and stable membership", () =>
        {
            foreach (var section in sections)
            foreach (var family in en.ItemFamilies(section))
            {
                var translated = fr.ItemFamilies(section).Single(c => c.ItemFamily == family.ItemFamily);
                Check(translated.Count == family.Count, "Language changed group count");
                Check(family.Label != family.ItemFamily && translated.Label != family.ItemFamily, "Missing translation");
                Check(en.Search(null, section, itemFamily: family.ItemFamily).Select(r => r.Id).OrderBy(x => x)
                    .SequenceEqual(fr.Search(null, section, itemFamily: family.ItemFamily).Select(r => r.Id).OrderBy(x => x)), "Language changed membership");
            }
        });
    }
}
