using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void ShieldTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var rows = en.Search(null, ItemSection.Shield);
        ShieldData S(string id) => rows.Single(r => r.Id == id).Shield!;
        Run("Shield: canonical IDs, visibility and parameter identity", () =>
        {
            Check(rows.Length == 133 && rows.All(r => r.Shield != null && r.Armor == null && r.Weapon == null), "Shield projection count");
            Check(rows.All(r => !r.Item.Placeholder) && catalog.Find("010285") is { Placeholder: true }, "Technical entry visibility");
            Check(en.Search(null, ItemSection.All).Length == 793, "Normal catalogue count");
            Check(en.Search(null, ItemSection.Armor).All(r => r.Shield == null), "Armor isolation");
            Check(en.Search(null, ItemSection.Weapon).All(r => r.Shield == null), "Weapon isolation");
            using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items.json")));
            foreach (var item in catalog.All.Where(i => i.Category == "shield"))
            {
                var original = raw.RootElement.GetProperty("Items").GetProperty(item.Id);
                foreach (var field in item.Parameters.EnumerateObject())
                    Check(original.GetProperty(field.Name).GetInt32() == field.Value.GetInt32(), "Mismatch " + item.Id + " " + field.Name);
            }
        });
        Run("Shield: GC reference ranges, requirements and resistances", () =>
        {
            Check(S("01021E") is { Stars: 10, MinDfp: 75, MaxDfp: 84, MinEvp: 100, MaxEvp: 109, RequiredLevel: 41, Efr: 30, Eic: 30, Eth: 30, Edk: 5, Elt: 5 }, "Attribute Wall");
            Check(S("010229") is { Stars: 10, MinDfp: 163, MaxDfp: 212, MinEvp: 175, MaxEvp: 189, RequiredLevel: 125, Efr: 20, Eic: 27, Eth: 20, Edk: 0, Elt: 0 }, "Standstill Shield");
            Check(S("010200") is { Stars: 0, RequiredLevel: 1, MinDfp: 2, MaxDfp: 6, MinEvp: 25, MaxEvp: 29 }, "Barrier calculated range");
            Check(S("01024B") is { Stars: 7, RequiredLevel: 6, MinDfp: 2, MaxDfp: 6 }, "Assist Barrier");
            Check(S("010220") is { MinDfp: 0, MaxDfp: 0, MinEvp: 0, MaxEvp: 0, RequiredLevel: 66 }, "Combat Gear zero values");
            Check(S("010227") is { RequiredLevel: 108, Stars: 11 }, "Red Ring local values (not proof of acquisition)");
            Check(rows.All(r => r.Shield!.RequiredLevel is >= 1 and <= 200 && r.Shield.Stars is >= 0 and <= 12), "Named shield numeric values");
        });
        Run("Shield: class masks, uncertain codes and absent fields", () =>
        {
            Check(GameConstants.Classes.All(c => S("01021E").CanEquip(c) == true), "Attribute Wall classes");
            Check(GameConstants.Classes.Where(c => S("010229").CanEquip(c) == true).SequenceEqual(GameConstants.Classes.Where(c => c.StartsWith("HU") || c.StartsWith("RA"))), "Standstill Shield classes");
            Check(GameConstants.Classes.Where(c => S("010218").CanEquip(c) == true).SequenceEqual(new[] { "HUcast", "HUcaseal", "RAcast", "RAcaseal" }), "S-PARTS android restriction");
            Check(rows.Count(r => r.Shield!.Access == ShieldAccess.Standard) == 21, "Standard shields");
            Check(rows.Count(r => r.Shield!.Access == ShieldAccess.Referenced) == 39, "Documented shields");
            Check(rows.Count(r => r.Shield!.Access == ShieldAccess.Variant) == 53, "Unverified codes");
            Check(S("010227").Access == ShieldAccess.NoOfficialRoute && S("010233").Access == ShieldAccess.Unknown, "Ring access uncertainty");
            Check(rows.Where(r => r.Shield!.Access == ShieldAccess.Variant).All(r => r.Warning != null), "Variant warning absent");
            Check(S("010253").Id != S("010254").Id && S("010233").MinDfp != S("010253").MinDfp, "Ring identifiers merged");
            using var missing = JsonDocument.Parse("{}");
            var unknown = new ShieldData(new EncyclopediaItem("0102FF", "shield", 501, "Test", "Test", false, missing.RootElement), new EquipmentTables());
            Check(unknown.Stars == null && unknown.RequiredLevel == null && unknown.MaxDfp == null && unknown.Efr == null && unknown.CanEquip("HUmar") == null && unknown.Access == ShieldAccess.Unknown, "Missing fields invented");
        });
        Run("Shield: localized colored facts and category filter isolation", () =>
        {
            foreach (var (browser, french) in new[] { (fr, true), (en, false) })
            {
                var row = browser.Search("010229", ItemSection.Shield).Single();
                var facts = browser.Facts(row);
                string Fact(string key) => facts.Single(f => f.Label == Loc.T(key, french)).Value;
                Check(Fact("Items.Code") == "010229" && Fact("Armor.Dfp") == "163 – 212" && Fact("Armor.Level") == "125", "Reference facts");
                Check(!facts.Any(f => f.Label == Loc.T("Armor.Slots", french)), "Shield unit slots displayed");
                Check(Fact("Items.Description") == row.Item.Description(french), "Active language");
                foreach (var resistance in new[] { "EFR", "EIC", "ETH", "EDK", "ELT" })
                    Check(facts.Any(f => f.Label == resistance && f.Stat == resistance), "Missing resistance color " + resistance);
                Check(facts.Any(f => f.Stat == "Rarity" && f.Value == "10 ★") && facts.Any(f => f.Stat == "DFP"), "Compact color binding");
                Check(!facts.Any(f => f.Label.StartsWith("Shield.") || f.Value.StartsWith("Shield.")), "Missing localization");
                Check(browser.Search(null, ItemSection.Shield, new WeaponFilter(Family: WeaponFamily.Rifle)).Length == 133, "Weapon filter leaked");
            }
        });
    }
}
