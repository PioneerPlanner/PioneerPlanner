using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void UnitEncyclopediaTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var rows = en.Search(null, ItemSection.Unit);
        UnitData U(string id) => rows.Single(r => r.Id == id).Unit!;
        Run("Units: identity, visibility and parameter concordance", () =>
        {
            Check(rows.Length == 72 && rows.All(r => r.Unit != null && !r.Item.Placeholder), "Named Units");
            Check(catalog.Find("010348") is { Placeholder: true } && en.Search("010348", ItemSection.Unit).Length == 0, "Technical Unit");
            Check(en.Search(null, ItemSection.All).Length == 793, "Normal catalogue count");
            Check(en.Search(null, ItemSection.Armor).All(r => r.Unit == null), "Other category changed");
            using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items.json")));
            foreach (var item in catalog.All.Where(i => i.Category == "unit"))
                foreach (var field in item.Parameters.EnumerateObject())
                    Check(raw.RootElement.GetProperty("Items").GetProperty(item.Id).GetProperty(field.Name).GetInt32() == field.Value.GetInt32(), "Unit parameter mismatch " + item.Id);
        });
        Run("Units: base bonuses, resistance order and optimizer agreement", () =>
        {
            Check(U("010303").Bonuses().Single() == ("ATP", 50m), "God/Power");
            Check(U("01030B").Bonuses().Single() == ("ATA", 15m), "God/Arm");
            Check(U("010320").Stars == 11 && U("010320").Bonuses().Count == 6, "God/Ability stars and bonus count");
            Check(U("010320").Bonuses().Single(b => b.Stat == "ATA").Amount == 2m && U("010320").Bonuses().Where(b => b.Stat != "ATA").All(b => b.Amount == 20m), "God/Ability");
            Check(U("01031E").Bonuses().Single(b => b.Stat == "ATA").Amount == 0.5m, "Fractional Master/Ability ATA model");
            Check(U("01032C").Bonuses().Single() == ("ELT", 15m) && U("01032F").Bonuses().Single() == ("EDK", 15m), "Resistance order");
            Check(U("010332").Bonuses().Count == 5 && U("010332").Bonuses().All(b => b.Amount == 9m), "Perfect/Resist");
            Check(U("010303").Modifier == 2 && U("010341").Modifier == 0, "Modifier retained but not simulated");
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items_catalog.json")));
            var optimizer = OptimizerUnits.Load(doc.RootElement.GetProperty("items"), "en");
            Check(rows.All(r => optimizer[r.Id].Stat == r.Unit!.Stat && optimizer[r.Id].Amount == r.Unit.Amount), "Optimizer baseline differs");
        });
        Run("Units: special effects do not become fabricated stat bonuses", () =>
        {
            Check(U("010341").EffectKey == "Battle" && U("010341").Bonuses().Count == 0 && U("010341").Amount == 20, "Battle raw value not a verified percent");
            Check(U("01033E").EffectKey == "Technique" && U("01033E").Amount == 3, "God/Technique");
            Check(U("010347").EffectKey == "Shock" && U("010344").EffectKey == "Slow", "Cure order");
            Check(U("010335").EffectKey == "Hp" && U("010338").EffectKey == "Tp" && U("01033B").EffectKey == "Pb", "Recovery effects");
            using var missing = JsonDocument.Parse("{}");
            var unknown = new UnitData(new EncyclopediaItem("0103FF", "unit", 1, "Test", "Test", false, missing.RootElement), new EquipmentTables());
            Check(unknown.Stars == null && unknown.Amount == null && unknown.Bonuses().Count == 0 && unknown.EffectKey == null, "Missing values invented");
        });
        Run("Units: historical Battle speeds and no stacking", () =>
        {
            Check(U("01033F").HistoricalBattlePercent == 10 && U("010340").HistoricalBattlePercent == 20 && U("010341").HistoricalBattlePercent == 30, "Historical GC Battle rates");
            Check(rows.Where(r => r.Unit!.HistoricalBattlePercent.HasValue).Count() == 3, "Unexpected Battle rate");
            var facts = en.Facts(en.Search("010341", ItemSection.Unit).Single());
            Check(facts.Any(f => f.Label == Loc.T("Unit.BattleRate", false) && f.Value == "+30 %" && f.Stat == "Positive"), "God/Battle speed");
            Check(facts.Any(f => f.Value == Loc.T("Unit.BattleCaveat", false)) && facts.Any(f => f.Value == Loc.T("Unit.BattleStack", false)), "Battle scope and stacking");
        });
        Run("Units: modifier calculation and generation scope", () =>
        {
            Check(U("010300").VariantBonuses().SequenceEqual(new[] { ("--", 3), ("-", 4), ("+", 6), ("++", 7) }), "Knight/Power variants");
            Check(U("010303").VariantBonuses().SequenceEqual(new[] { ("--", 46), ("-", 48), ("+", 52), ("++", 54) }), "God/Power variants");
            Check(U("010307").VariantBonuses().Last().Amount == 46 && U("01030F").VariantBonuses().Last().Amount == 54, "Per-unit modifier steps");
            Check(rows.Count(r => r.Unit!.VariantBonuses().Count > 0) == 16, "Modifier scope");
            Check(U("010313").VariantBonuses().Count == 0 && U("010320").VariantBonuses().Count == 0 && U("010341").VariantBonuses().Count == 0, "Unsupported variants");
            Check(U("010303").Bonuses().Single() == ("ATP", 50m), "Base bonus must remain unchanged");
            var facts = fr.Facts(fr.Search("010303", ItemSection.Unit).Single());
            Check(facts.Any(f => f.Label == Loc.T("Unit.Variant", true) + " ++" && f.Value == "ATP +54" && f.Stat == "Positive"), "Variant display");
            Check(facts.Any(f => f.Value == Loc.T("Unit.VariantScope", true)), "Variant uncertainty");
        });
        Run("Units: recovery estimates and missing parameters", () =>
        {
            Check(U("010335").IndicativeRecoverySeconds == 8 && U("010338").IndicativeRecoverySeconds == 11 && U("01033B").IndicativeRecoverySeconds == 23, "Recovery candidate rates");
            Check(rows.Count(r => r.Unit!.IndicativeRecoverySeconds.HasValue) == 9, "Recovery scope");
            var facts = fr.Facts(fr.Search("01033B", ItemSection.Unit).Single());
            Check(facts.Any(f => f.Value == "1 PB / 23 s (à confirmer)" && f.Stat == null) && facts.Any(f => f.Value == Loc.T("Unit.RecoveryCaveat", true)), "Recovery estimate must be qualified");
            using var missing = JsonDocument.Parse("{}");
            var unknown = new UnitData(new EncyclopediaItem("010341", "unit", 1, "Test", "Test", false, missing.RootElement), new EquipmentTables());
            Check(unknown.HistoricalBattlePercent == null && unknown.IndicativeRecoverySeconds == null && unknown.VariantBonuses().Count == 0, "Missing parameters invented");
        });
        Run("Units: technique caps and targeted Cure protection", () =>
        {
            foreach (string id in new[] { "01033C", "01033D", "01033E" })
                Check(en.Facts(en.Search(id, ItemSection.Unit).Single()).Any(f => f.Value == Loc.T("Unit.TechCap", false)), "Technique cap missing");
            foreach (var row in rows.Where(r => r.Unit!.Family == "Cure"))
                Check(en.Facts(row).Any(f => f.Value == Loc.T("Unit.CureScope", false)), "Cure scope missing");
            foreach (string key in new[] { "Unit.Variant", "Unit.VariantScope", "Unit.BattleRate", "Unit.BattleStack", "Unit.BattleCaveat", "Unit.RecoveryRate", "Unit.RecoveryFormat", "Unit.RecoveryCaveat", "Unit.TechCap", "Unit.CureScope" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing localization " + key);
        });
        Run("Units: GC Plus base-model audit and uncertainty boundaries", () =>
        {
            Check(rows.Length == 72 && rows.All(r => r.Unit!.Documented), "GC Plus base models");
            foreach (var row in rows)
            {
                int index = Convert.ToInt32(row.Id[4..], 16);
                Check(index >= 0 && index < 0x48 && row.Item.TextId == 0x2AF + index, "Audited model identity");
                Check(en.Facts(row).Any(f => f.Value == Loc.T("Unit.Referenced", false)), "Documented EN label");
                var frenchRow = fr.Search(row.Id, ItemSection.Unit).Single();
                Check(fr.Facts(frenchRow).Any(f => f.Value == Loc.T("Unit.Referenced", true)), "Documented FR label");
            }
            using var missing = JsonDocument.Parse("{}");
            UnitData Unknown(string id, int textId, bool placeholder = false) => new(
                new EncyclopediaItem(id, "unit", textId, "Test", "Test", placeholder, missing.RootElement), new EquipmentTables());
            foreach (var unknown in new[] { Unknown("010348", 0x2F7, true), Unknown("010349", 0x2F8),
                Unknown("010341", 1), Unknown("010341", 0x2F0, true) })
                Check(!unknown.Documented && new UnitFilter(Scope: UnitScope.Uncertain).Matches(unknown), "Unreviewed model marked documented");
            // Documentation of a base model must not certify its special effects.
            Check(en.Facts(en.Search("010341", ItemSection.Unit).Single()).Any(f => f.Value == Loc.T("Unit.BattleCaveat", false)), "Battle caveat lost");
            Check(en.Facts(en.Search("010303", ItemSection.Unit).Single()).Any(f => f.Value == Loc.T("Unit.VariantScope", false)), "Variant caveat lost");
            Check(en.Facts(en.Search("010335", ItemSection.Unit).Single()).Any(f => f.Value == Loc.T("Unit.RecoveryCaveat", false)), "Recovery caveat lost");
        });
        Run("Units: bilingual facts, colors and stable selection", () =>
        {
            var godEn = en.Search("010320", ItemSection.Unit).Single();
            var godFr = fr.Search("010320", ItemSection.Unit).Single();
            Check(godEn.Id == godFr.Id && EncyclopediaBrowser.Select(rows, godEn.Id, null)?.Id == godEn.Id, "Canonical selection");
            Check(en.Facts(godEn).Any(f => f.Label == "ATA" && f.Value == "+2" && f.Stat == "Positive"), "God/Ability color");
            Check(fr.Facts(godFr).Any(f => f.Label == Loc.T("Weapon.Stars", true) && f.Value == "11 ★" && f.Stat == "Rarity"), "Rarity color");
            var masterFr = fr.Facts(fr.Search("01031E", ItemSection.Unit).Single());
            Check(masterFr.Any(f => f.Label == "ATA" && f.Value == "+0,5"), "Localized fractional ATA");
            var battle = en.Facts(en.Search("010341", ItemSection.Unit).Single());
            Check(battle.Any(f => f.Value == Loc.T("Unit.Effect.Battle", false)) && !battle.Any(f => f.Value.Contains("20%") || f.Value.Contains("20 %")), "Raw speed treated as percent");
            Check(fr.Facts(godFr).Any(f => f.Value == Loc.T("Unit.ModifiersPending", true)), "Modifier scope missing");
            foreach (string key in new[] { "Unit.Source", "Unit.Slot", "Unit.Family.Stats", "Unit.Effect.Battle", "Unit.TimingPending" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing localization " + key);
        });
    }
}
