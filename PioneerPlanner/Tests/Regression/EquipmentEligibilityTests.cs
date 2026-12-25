using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void EquipmentEligibilityTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var browser = new EncyclopediaBrowser(catalog, false);
        ItemRow Row(string id, ItemSection section) => browser.Search(id, section).Single(r => r.Id == id);
        var ranger = new EquipmentProfile("RAmar", 1, null, 162, null);
        Run("Equipment eligibility: weapon thresholds, class caps and absent requirements", () =>
        {
            var frozen = Row("004500", ItemSection.Weapon);
            EquipmentEligibilityResult CheckFrozen(EquipmentProfile p) => EquipmentEligibility.Evaluate(frozen, p);
            Check(CheckFrozen(ranger).State == EligibilityState.Met, "Exact ATA boundary");
            Check(CheckFrozen(ranger with { Ata = 161 }).State == EligibilityState.Unmet, "Below ATA boundary");
            Check(CheckFrozen(ranger with { Ata = null }).State == EligibilityState.Unknown, "Missing ATA");
            Check(CheckFrozen(ranger with { ClassName = "HUmar" }).State == EligibilityState.Unmet, "Class mismatch");
            Check(CheckFrozen(ranger with { ClassName = null }).State == EligibilityState.Unknown, "Missing class");
            Check(CheckFrozen(ranger).Conditions.Single(c => c.Key == "ATP").State == EligibilityState.Met, "Zero requirement");
            var axe = Row("00A900", ItemSection.Weapon);
            Check(EquipmentEligibility.Evaluate(axe, ranger with { ClassName = "FOnewearl", Atp = 800 }).State == EligibilityState.Unmet, "Unreachable class cap");
            var saber = Row("000100", ItemSection.Weapon);
            Check(EquipmentEligibility.Evaluate(saber, ranger with { Atp = 30 }).State == EligibilityState.Met, "ATP boundary");
            var cane = Row("000A00", ItemSection.Weapon);
            Check(EquipmentEligibility.Evaluate(cane, ranger with { ClassName = "FOmar", Mst = 49 }).State == EligibilityState.Unmet, "MST threshold");
            Check(EquipmentEligibility.Evaluate(cane, ranger with { ClassName = "FOmar", Mst = 50 }).State == EligibilityState.Met, "MST boundary");
        });
        Run("Equipment eligibility: defensive level and class conditions", () =>
        {
            var armor = Row("010129", ItemSection.Armor);
            var compatible = GameConstants.Classes.First(c => armor.Armor!.CanEquip(c) == true);
            var p = ranger with { ClassName = compatible, Level = 101 };
            Check(EquipmentEligibility.Evaluate(armor, p).State == EligibilityState.Met, "Guard Wave level 101");
            Check(EquipmentEligibility.Evaluate(armor, p with { Level = 100 }).State == EligibilityState.Unmet, "Guard Wave level 100");
            Check(EquipmentEligibility.Evaluate(armor, p with { Level = 201 }).State == EligibilityState.Unknown, "Invalid level");
            var shield = Row("01023B", ItemSection.Shield);
            Check(EquipmentEligibility.Evaluate(shield, ranger with { Level = 13 }).State == EligibilityState.Met, "Anti Merge level 13");
            Check(EquipmentEligibility.Evaluate(shield, ranger with { Level = 12 }).State == EligibilityState.Unmet, "Anti Merge level 12");
            Check(EquipmentEligibility.Evaluate(Row("01011E", ItemSection.Armor), ranger with { Level = 200 }).State == EligibilityState.Unmet, "Android-only armor");
        });
        Run("Equipment eligibility: unknown data, scope and bilingual non-mutating evaluation", () =>
        {
            using var missing = JsonDocument.Parse("{}");
            var item = new EncyclopediaItem("0101FF", "armor", 501, "Test", "Test", false, missing.RootElement);
            var incomplete = new ItemRow(item, ItemSection.Armor, "Test", null, null, Armor: new ArmorData(item, new EquipmentTables()));
            Check(EquipmentEligibility.Evaluate(incomplete, ranger).State == EligibilityState.Unknown, "Missing data treated as zero");
            var rows = browser.Search(null, ItemSection.All);
            Check(rows.Count(EquipmentEligibility.Supports) == 491, "Evaluation scope");
            foreach (var row in rows.Where(EquipmentEligibility.Supports))
            {
                var before = browser.Facts(row).ToArray();
                var result = EquipmentEligibility.Evaluate(row, ranger);
                Check(result.Conditions.Count == (row.Weapon != null ? 4 : 2), "Requirement coverage " + row.Id);
                Check(before.SequenceEqual(browser.Facts(row)), "Evaluation mutated facts " + row.Id);
            }
            foreach (var key in new[] { "Equip.Title", "Equip.Help", "Equip.Met", "Equip.Unmet", "Equip.Unknown", "Equip.Note", "Equip.Row.Unknown" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing bilingual key " + key);
            Check(browser.Search(null, ItemSection.All).Length == 793, "Catalog changed");
        });
    }
}
