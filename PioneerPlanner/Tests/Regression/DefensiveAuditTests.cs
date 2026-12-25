using System.IO;
using System.Linq;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void DefensiveAuditTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        Run("Defense audit: documented models and unresolved codes preserved", () =>
        {
            var documented = new DefensiveFilter(Scope: DefenseScope.Documented);
            var uncertain = new DefensiveFilter(Scope: DefenseScope.Uncertain);
            Check(en.Search(null, ItemSection.Armor, defense: documented).Length == 53, "All named armor models documented");
            Check(en.Search(null, ItemSection.Armor, defense: uncertain).Length == 0, "Armor status count");
            Check(en.Search(null, ItemSection.Shield, defense: documented).Length == 60, "Documented shield count");
            Check(en.Search(null, ItemSection.Shield, defense: uncertain).Length == 72, "Unresolved shields retained");
            Check(en.Search(null, ItemSection.Shield).Length == 133, "No shield removed");
            Check(en.Search("010252", ItemSection.Shield, defense: documented).Single().Id == "010252", "Ragol Ring documented");
            Check(en.Search("010233", ItemSection.Shield, defense: uncertain).Single().Id == "010233", "Blue Ring code unresolved");
            Check(en.Search("010253", ItemSection.Shield, defense: uncertain).Single().Id == "010253", "Ring variant retained");
            Check(en.Search(null, ItemSection.All).Length == 793, "Normal catalogue unchanged");
        });
        Run("Defense audit: combinations and historical online acquisition", () =>
        {
            foreach (var (browser, french) in new[] { (en, false), (fr, true) })
            {
                var safety = browser.Search("01022A", ItemSection.Shield).Single();
                var love = browser.Search("01012D", ItemSection.Armor).Single();
                Check(safety.Shield!.InheritsDefenseBonuses && love.Armor!.CombinationWithoutBonus, "Combination classification");
                Check(DefensiveFilter.SortValue(safety.Shield!, DefenseSort.MaxDfp) == null && DefensiveFilter.SortValue(love.Armor!, DefenseSort.MaxEvp) == null, "Non-drop max sorting");
                foreach (var row in new[] { safety, love })
                {
                    var facts = browser.Facts(row);
                    Check(facts.Any(f => f.Label == Loc.T("Defense.BaseDfp", french)) && !facts.Any(f => f.Label == Loc.T("Armor.Dfp", french)), "Combination displayed as a drop range");
                    Check(facts.Any(f => f.Value == Loc.T("Defense.HistoricalOnline", french)), "Historical online note");
                }
                Check(browser.Facts(safety).Any(f => f.Value == Loc.T("Defense.Inherited", french)), "Safety Heart inheritance note");
                Check(browser.Facts(love).Any(f => f.Value == Loc.T("Defense.FixedCombination", french)), "Love Heart fixed combination note");
                Check(browser.Facts(browser.Search("010129", ItemSection.Armor).Single()).Any(f => f.Label == Loc.T("Armor.Dfp", french) && f.Value == "173 – 222"), "Normal drop range changed");
            }
        });
    }
}
