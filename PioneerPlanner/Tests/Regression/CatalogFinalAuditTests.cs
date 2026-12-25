using System;
using System.IO;
using System.Linq;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void CatalogFinalAuditTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var sections = new[] { ItemSection.Mag, ItemSection.Consumable, ItemSection.Other };
        Run("Final catalog audit: bilingual identities and explicit hidden-code coverage", () =>
        {
            var visible = en.Search(null, ItemSection.All);
            var visibleIds = visible.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            Check(visible.Length == 793 && visibleIds.Count == 793, "Visible identities");
            Check(visibleIds.SetEquals(fr.Search(null, ItemSection.All).Select(r => r.Id)), "Language changed catalog coverage");
            var allWeapons = en.Search(null, ItemSection.Weapon, new WeaponFilter(Scope: WeaponScope.AllCodes));
            Check(allWeapons.Length == 789 && allWeapons.Select(r => r.Id).ToHashSet().SetEquals(catalog.All.Where(i => i.Category == "weapon").Select(i => i.Id)), "Weapon diagnostic coverage");
            var hiddenWeapons = allWeapons.Where(r => !visibleIds.Contains(r.Id)).ToArray();
            Check(hiddenWeapons.Length == 484 && hiddenWeapons.Count(r => r.Weapon!.Access == WeaponAccess.EsOption) == 480 &&
                hiddenWeapons.Count(r => r.Weapon!.Access == WeaponAccess.Unavailable) == 3 &&
                hiddenWeapons.Count(r => r.Weapon!.Access == WeaponAccess.Technical) == 1, "Hidden weapon classification changed");
            var hiddenOther = catalog.All.Where(i => i.Category != "weapon" && !visibleIds.Contains(i.Id)).ToArray();
            Check(hiddenOther.Length == 5 && hiddenOther.All(i => i.Placeholder), "Non-weapon identity lost");
            Check(visible.Length + hiddenWeapons.Length + hiddenOther.Length == catalog.All.Count && catalog.All.Count == 1282, "Catalog coverage");
            foreach (var item in catalog.All)
            {
                Check(ReferenceEquals(item, catalog.Find(item.Id.ToLowerInvariant())), "Canonical lookup " + item.Id);
                var packed = Convert.ToInt32(item.Category == "mag" ? item.Id + "00" : item.Id, 16);
                Check(ReferenceEquals(item, catalog.FindPacked(packed)), "Packed lookup " + item.Id);
            }
        });
        Run("Final catalog audit: complete item-family labels and facts in both languages", () =>
        {
            foreach (var (browser, french) in new[] { (en, false), (fr, true) })
            foreach (var section in sections)
            {
                var rows = browser.Search(null, section);
                foreach (var row in rows)
                {
                    var key = EncyclopediaBrowser.BrowsingFamily(row.Item);
                    var group = browser.ItemFamilies(section).Single(c => c.ItemFamily == key);
                    Check(group.Label == Loc.T(key, french) && group.Label != key && !string.IsNullOrWhiteSpace(group.Label), "Family translation " + row.Id);
                    var subtype = browser.Facts(row).Where(f => f.Label == Loc.T("Items.Subtype", french)).ToArray();
                    Check(subtype.Length == 1 && subtype[0].Value == group.Label, "Sidebar/detail mismatch " + row.Id);
                }
            }
            foreach (var (key, count) in new[] { ("Mag.InitialMag", 1), ("Items.NormalMag", 35), ("Mag.EpisodeIIRare", 9), ("Items.CellForm", 20), ("Items.Unclassified", 1) })
                Check(en.ItemFamilies(ItemSection.Mag).Single(g => g.ItemFamily == key).Count == count, "MAG family count " + key);
            Check(en.Search(null, ItemSection.Mag, itemFamily: "Items.Unclassified").Single().Id == "0230", "Unconfirmed MAG must remain unclassified");
        });
        Run("Final catalog audit: exact selection and bilingual search across all 230 non-equipment entries", () =>
        {
            foreach (var section in sections)
            foreach (var row in en.Search(null, section))
            foreach (var browser in new[] { en, fr })
            {
                var family = EncyclopediaBrowser.BrowsingFamily(row.Item);
                string code = row.Item.Category == "mag" ? row.Id + "00" : row.Id;
                var found = browser.Search(code.ToLowerInvariant(), section, itemFamily: family);
                Check(EncyclopediaBrowser.Select(found, null, code)?.Id == row.Id, "Exact selection " + row.Id);
                foreach (var name in new[] { row.Item.EnglishName, row.Item.FrenchName })
                    Check(browser.Search(name.Trim(), section, itemFamily: family).Any(r => r.Id == row.Id), "Bilingual lookup " + row.Id);
            }
        });
    }
}
