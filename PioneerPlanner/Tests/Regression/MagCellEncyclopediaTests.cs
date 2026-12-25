using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void MagCellEncyclopediaTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var cells = en.Search(null, ItemSection.Other).Where(r => EncyclopediaBrowser.IsMagCellItem(r.Item)).ToArray();
        ItemFact[] Facts(EncyclopediaBrowser browser, string id) => browser.Facts(browser.Search(id, ItemSection.Other).Single()).ToArray();
        string[] Values(EncyclopediaBrowser browser, string id, string key, bool french = false) =>
            Facts(browser, id).Where(f => f.Label == Loc.T(key, french)).Select(f => f.Value).ToArray();
        string Name(int form, bool french = false) => catalog.Find($"02{form:X2}")!.Name(french).Trim();
        Run("MAG cell encyclopedia: canonical coverage and simulator agreement", () =>
        {
            Check(cells.Length == 17 && MagCells.Rules.Count == 18, "Cell count");
            Check(cells.Select(r => r.Id).ToHashSet().SetEquals(MagCells.Rules.Select(r => r.ItemId)), "Cell identity");
            Check(cells.All(r => ReferenceEquals(r.Item, catalog.Find(r.Id))), "Cell catalog reference");
            Check(en.Search(null, ItemSection.Other).Length == 120 && en.Search(null, ItemSection.All).Length == 793, "Counts changed");
            foreach (var row in cells)
            {
                var expected = MagCells.Rules.Where(r => r.ItemId == row.Id).SelectMany(r =>
                    Enumerable.Range(0, GameConstants.Sections.Length).Select(i => MagCells.Target(r, i)).Distinct()).Select(form => Name(form));
                Check(Values(en, row.Id, "CellFact.Result").SequenceEqual(expected), "Target mismatch " + row.Id);
                Check(Facts(en, row.Id).Where(f => f.Label == Loc.T("CellFact.Result", false)).All(f => f.Stat == "Positive"), "Result color");
            }
        });
        Run("MAG cell encyclopedia: Section ID branches and alternate Devil evolution", () =>
        {
            foreach (var id in new[] { "030C00", "030C01" })
            {
                var rule = MagCells.Rules.Single(r => r.ItemId == id);
                var result = Values(en, id, "CellFact.Result");
                var sections = Values(en, id, "CellFact.Sections");
                Check(result.SequenceEqual(new[] { Name(rule.Target), Name(rule.OddTarget) }), "Branch result");
                Check(sections.SequenceEqual(new[] {
                    string.Join(", ", GameConstants.Sections.Where((_, i) => i % 2 == 0)),
                    string.Join(", ", GameConstants.Sections.Where((_, i) => i % 2 == 1)) }), "Branch IDs");
            }
            Check(Values(en, "030E0E", "CellFact.Result").SequenceEqual(new[] { Name(47), Name(56) }), "Devil results");
            var conditions = Values(en, "030E0E", "CellFact.Requirements");
            Check(conditions.Length == 2 && conditions[0].Contains(Loc.T("Cell.Third", false)) && conditions[1].Contains(Name(47)), "Devil conditions");
        });
        Run("MAG cell encyclopedia: level, stats, IQ, sync and console chain requirements", () =>
        {
            string Requirements(string id) => string.Join("\n", Values(en, id, "CellFact.Requirements"));
            Check(Requirements("030C04").Contains("180") && Requirements("030C04").Contains("110%") && Requirements("030C04").Contains("120"), "Pian requirements");
            Check(Requirements("030C02").Contains("At least 2") && Requirements("030C02").Contains("70"), "RoboChao requirements");
            Check(Requirements("030C05").Contains("At least 4") && Requirements("030C05").Contains("35"), "Chao requirements");
            foreach (var rule in MagCells.Rules.Where(r => r.RequiredForm >= 0 && r.MinOwnerLevel > 0))
            {
                var requirement = Requirements(rule.ItemId);
                Check(requirement.Contains(Name(rule.RequiredForm)) && requirement.Contains("Character level ≥ " + rule.MinOwnerLevel), "Console form/owner level");
                if (rule.MinMagLevel > 0) Check(requirement.Contains("Mag level ≥ " + rule.MinMagLevel), "Console Mag level");
            }
        });
        Run("MAG cell encyclopedia: bilingual facts, uncertainty and unknown targets", () =>
        {
            foreach (var (browser, french) in new[] { (fr, true), (en, false) })
                foreach (var cell in cells)
                {
                    var facts = Facts(browser, cell.Id);
                    Check(facts.Any(f => f.Value == Loc.T("CellFact.AvailabilityNote", french)), "Acquisition caveat");
                    Check(facts.All(f => !f.Label.StartsWith("CellFact.") && !f.Value.StartsWith("CellFact.") && !f.Value.StartsWith("Cell.")), "Untranslated cell fact");
                }
            Check(Values(en, "030E16", "CellFact.Result").Length == 0 && Values(fr, "030E01", "CellFact.Result", true).Length == 0, "Non-cell misclassified");
            using var sample = JsonDocument.Parse("""
                {"schema_version":1,"items":{"030C00":{"category":"tool","text_id":1,"name":{"en":"Test cell","fr":"Cellule test"},"parameters":{},"placeholder_name":false}}}
                """);
            var small = new EncyclopediaBrowser(EncyclopediaCatalog.Parse(sample.RootElement), false);
            var factsMissing = Facts(small, "030C00");
            Check(factsMissing.Count(f => f.Label == Loc.T("CellFact.Result", false) && f.Value == Loc.T("Weapon.Unknown", false)) == 2, "Missing target invented");
        });
    }
}
