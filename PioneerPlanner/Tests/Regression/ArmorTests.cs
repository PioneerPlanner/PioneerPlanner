using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void ArmorTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var rows = en.Search(null, ItemSection.Armor);
        ArmorData A(string id) => rows.Single(r => r.Id == id).Armor!;
        Run("Armor: canonical catalog and parameter identity", () =>
        {
            Check(rows.Length == 53 && rows.All(r => r.Armor != null && r.Weapon == null), "Armor projection count");
            Check(rows.All(r => !r.Item.Placeholder) && catalog.Find("010135") is { Placeholder: true }, "Technical entry visibility");
            Check(en.Search(null, ItemSection.All).Length == 793, "Normal catalogue count");
            Check(en.Search(null, ItemSection.Weapon).All(r => r.Armor == null), "Weapon isolation");
            Check(en.Search(null, ItemSection.Shield).All(r => r.Armor == null), "Shield not in scope");
            using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items.json")));
            foreach (var item in catalog.All.Where(i => i.Category == "armor"))
            {
                var original = raw.RootElement.GetProperty("Items").GetProperty(item.Id);
                foreach (var field in item.Parameters.EnumerateObject())
                    Check(original.GetProperty(field.Name).GetInt32() == field.Value.GetInt32(), "Mismatch " + item.Id + " " + field.Name);
            }
        });
        Run("Armor: GC Plus reference ranges, level, rarity and resistance", () =>
        {
            Check(A("010129") is { Stars: 11, MinDfp: 173, MaxDfp: 222, MinEvp: 110, MaxEvp: 129, RequiredLevel: 101, Edk: 18, Elt: 20 }, "Guard Wave");
            Check(A("010131") is { Stars: 11, MinDfp: 235, MaxDfp: 284, MinEvp: 134, MaxEvp: 153, RequiredLevel: 152 }, "Aura Field");
            Check(A("010125") is { MinDfp: 105, MaxDfp: 112, MinEvp: 85, MaxEvp: 92, Efr: 5, Eic: 5, Eth: 5, Edk: 20, Elt: 25, RequiredLevel: 54 }, "Attribute Plate");
            Check(A("01011E") is { MinDfp: 115, MaxDfp: 124, MinEvp: 85, MaxEvp: 91, RequiredLevel: 51 }, "D-PARTS");
            Check(A("010100") is { RequiredLevel: 1, Stars: 0, MinDfp: 5, MaxDfp: 6, Efr: 5, Eic: 0 }, "Frame calculated generation range");
            Check(A("010120") is { MinDfp: 120, MaxDfp: 120, MinEvp: 100, MaxEvp: 100 }, "Fixed range");
            Check(rows.All(r => r.Armor!.RequiredLevel is >= 1 and <= 200 && r.Armor.Stars is >= 0 and <= 12), "Valid named armor data");
        });
        Run("Armor: class eligibility and unknown numeric fields", () =>
        {
            Check(GameConstants.Classes.All(c => A("010100").CanEquip(c) == true), "Frame classes");
            Check(GameConstants.Classes.Where(c => A("01011E").CanEquip(c) == true).SequenceEqual(new[] { "HUcast", "HUcaseal", "RAcast", "RAcaseal" }), "Android only");
            Check(A("010131").CanEquip("RAcast") == false && A("010131").CanEquip("RAmar") == true, "Aura Field species");
            Check(A("01012D").CanEquip("HUnewearl") == true && A("01012D").CanEquip("HUmar") == false, "Love Heart sex");
            Check(ArmorData.DropUpperBound(10, 0) == 10 && ArmorData.DropUpperBound(10, 1) == 10 && ArmorData.DropUpperBound(10, 8) == 17, "Range semantics");
            Check(ArmorData.DropUpperBound(null, 0) == null && ArmorData.DropUpperBound(5, null) == null && ArmorData.DropUpperBound(5, -1) == null, "Missing range");
            using var missing = JsonDocument.Parse("{}");
            var unknown = new ArmorData(new EncyclopediaItem("0101FF", "armor", 501, "Test", "Test", false, missing.RootElement), new EquipmentTables());
            Check(unknown.Stars == null && unknown.RequiredLevel == null && unknown.MaxDfp == null && unknown.Efr == null && unknown.CanEquip("HUmar") == null && unknown.Access == ArmorAccess.Unknown, "Missing fields invented");
        });
        Run("Armor: bilingual facts, conservative access and category isolation", () =>
        {
            Check(rows.Count(r => r.Armor!.Access == ArmorAccess.Standard) == 24, "Standard models");
            Check(A("010129").Access == ArmorAccess.Referenced && A("010118").Access == ArmorAccess.Referenced && A("010118").HistoricalOnlineOnly, "Historical online reward documented");
            foreach (var (browser, french) in new[] { (fr, true), (en, false) })
            {
                var row = browser.Search("010129", ItemSection.Armor).Single();
                var facts = browser.Facts(row);
                string Fact(string key) => facts.Single(f => f.Label == Loc.T(key, french)).Value;
                Check(Fact("Items.Code") == "010129" && Fact("Armor.Dfp") == "173 – 222" && Fact("Armor.Level") == "101", "Reference facts");
                Check(Fact("Armor.Slots") == Loc.T("Armor.SlotRule", french), "Slot rule");
                Check(Fact("Items.Description") == row.Item.Description(french), "Active language");
                Check(facts.Any(f => f.Stat == "Rarity" && f.Value == "11 ★") && facts.Any(f => f.Stat == "DFP"), "Compact color binding");
                foreach (var resistance in new[] { "EFR", "EIC", "ETH", "EDK", "ELT" })
                    Check(facts.Single(f => f.Label == resistance).Stat == resistance, "Missing resistance color " + resistance);
                Check(!facts.Any(f => f.Label.StartsWith("Armor.") || f.Value.StartsWith("Armor.")), "Missing localization");
                Check(browser.Search(null, ItemSection.Armor, new WeaponFilter(Family: WeaponFamily.Rifle)).Length == 53, "Weapon filter leaked");
            }
        });
    }
}
