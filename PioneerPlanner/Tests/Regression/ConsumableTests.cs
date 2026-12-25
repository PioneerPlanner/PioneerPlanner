using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void ConsumableTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var rows = en.Search(null, ItemSection.Consumable);
        ItemFact[] Facts(EncyclopediaBrowser browser, string id) => browser.Facts(browser.Search(id, ItemSection.Consumable).Single()).ToArray();
        Run("Consumables: canonical identity, coverage and local parameter concordance", () =>
        {
            Check(rows.Length == 44 && rows.Count(r => r.Id.StartsWith("0302")) == 19 && rows.Count(r => r.Id.StartsWith("030B")) == 7, "Consumable count");
            Check(rows.All(r => ReferenceEquals(r.Item, catalog.Find(r.Id))), "Identity lost");
            Check(rows.All(r => en.Facts(r).Any(f => f.Label == Loc.T("Consumable.Effect", false))), "Missing effect");
            Check(en.Search(null, ItemSection.All).Length == 793 && en.Search(null, ItemSection.Other).Length == 120, "Category changed");
            using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items.json")));
            foreach (var r in rows)
                foreach (var field in r.Item.Parameters.EnumerateObject())
                    Check(raw.RootElement.GetProperty("Items").GetProperty(r.Id).GetProperty(field.Name).GetInt32() == field.Value.GetInt32(), "Parameter mismatch " + r.Id);
        });
        Run("Consumables: materials and grinders without optimizer changes", () =>
        {
            string[] stats = { "ATP", "MST", "EVP", "HP", "TP", "DFP", "LCK" };
            for (int i = 0; i < stats.Length; i++)
                Check(Facts(en, "030B0" + i).Any(f => f.Value == stats[i] + " +2" && f.Stat == "Positive"), "Material effect");
            Check(Facts(fr, "030B00").Any(f => f.Value.Contains("250") && f.Value.Contains("150")), "Shared budget");
            Check(Facts(en, "030B04").Any(f => f.Value.Contains("125")) && Facts(en, "030B04").Any(f => f.Value == Loc.T("Consumable.Note.TpAccess", false)), "TP caveat");
            foreach (string id in new[] { "030B01", "030B04", "030100", "030102" })
                Check(Facts(en, id).Any(f => f.Value == Loc.T("Consumable.Note.NoAndroid", false)), "Android restriction");
            for (int i = 0; i < 3; i++)
                Check(Facts(en, "030A0" + i).Any(f => f.Value == "Grind +" + (i + 1) && f.Stat == "Positive"), "Grind amount");
            Check(Facts(en, "030F00").Any(f => f.Value == Loc.T("Consumable.Effect.AddSlot", false)), "AddSlot");
        });
        Run("Consumables: MAG food prices, recovery and disk scope", () =>
        {
            Check(rows.Count(r => en.Facts(r).Any(f => f.Label == Loc.T("Consumable.MagFood", false))) == 11, "Food count");
            for (int i = 0; i < GameConstants.FoodIds.Length; i++)
            {
                int cost = GameConstants.FoodPrices[i];
                Check(Facts(en, GameConstants.FoodIds[i]).Any(f => f.Label == Loc.T("Consumable.FoodPrice", false) && f.Value == cost.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("en-US")) + " Meseta"), "MAG reference price");
            }
            Check(Facts(en, "030B00").All(f => f.Label != Loc.T("Consumable.FoodPrice", false)), "Raw material cost exposed as price");
            Check(Facts(fr, "030000").Any(f => f.Value == Loc.T("Consumable.Note.Recovery", true)) && Facts(fr, "030002").Any(f => f.Value == Loc.T("Consumable.Effect.HpFull", true)), "Recovery");
            Check(rows.Where(r => r.Id.StartsWith("0302")).All(r => en.Facts(r).Any(f => f.Value == Loc.T("Consumable.Note.DiskLevel", false))), "Disk level scope");
        });
        Run("Consumables: localized facts and missing or unknown parameters", () =>
        {
            foreach (var (browser, french) in new[] { (fr, true), (en, false) })
                foreach (var row in browser.Search(null, ItemSection.Consumable))
                    Check(browser.Facts(row).All(f => !f.Label.StartsWith("Consumable.") && !f.Value.StartsWith("Consumable.") && !string.IsNullOrWhiteSpace(f.Value)), "Untranslated fact " + row.Id);
            using var sample = JsonDocument.Parse("""
                {"schema_version":1,"items":{"030AFF":{"category":"tool","text_id":1,"name":{"en":"Test","fr":"Test"},"parameters":{"Amount":3,"Cost":999},"placeholder_name":false},"030A00":{"category":"tool","text_id":2,"name":{"en":"Test grinder","fr":"Test grinder"},"parameters":{},"placeholder_name":false}}}
                """);
            var small = new EncyclopediaBrowser(EncyclopediaCatalog.Parse(sample.RootElement), false);
            foreach (var row in small.Search(null, ItemSection.Consumable))
                Check(small.Facts(row).All(f => f.Label != Loc.T("Consumable.Effect", false) && f.Label != Loc.T("Consumable.FoodPrice", false)), "Invented effect or price");
        });
    }
}
