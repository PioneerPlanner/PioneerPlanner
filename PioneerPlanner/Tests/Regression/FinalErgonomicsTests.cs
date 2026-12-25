using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void FinalErgonomicsTests(string data)
    {
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        var table = new DropTableCatalog(items, enemies);
        Run("Final farm labels: homonyms distinguished in both languages without changing identities", () =>
        {
            foreach (bool french in new[] { false, true })
            {
                foreach (var row in table.Rows.GroupBy(r => r.Item.Id).Select(g => g.First()))
                {
                    string name = row.ItemName(french);
                    bool ambiguous = items.All.Any(i => !i.Placeholder && i.Id != row.Item.Id &&
                        string.Equals(i.Name(french).Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
                    Check(table.DisplayItemName(row, french) == (ambiguous ? name + " · " + row.Item.Id : name), "Ambiguous farm label " + row.Item.Id);
                }
                Check(table.Rows.Where(r => r.Item.EnglishName.Equals("AGITO", StringComparison.OrdinalIgnoreCase))
                    .Select(r => table.DisplayItemName(r, french)).Distinct().Count() == 6, "AGITO labels merged");
            }
            Check(table.Rows.Count == 5549 && table.Rows.Select(r => r.Item.Id).Distinct().Count() == 332, "Farm scope changed");
            Check(FarmObjectiveCatalog.ZoneName("Temple") == "Temple VR" && FarmObjectiveCatalog.ZoneName("Forest") == "Forest", "English farm zone labels changed");
        });
        Run("Final combination links: all supported result recipes retain exact base, material and requirements", () =>
        {
            var recipes = items.All.Where(i => !i.Placeholder && EncyclopediaBrowser.IsCombinationMaterial(i))
                .SelectMany(i => items.Equipment.MaterialRecipes(i.Id).Select(r => (Material: i.Id, Recipe: r))).ToArray();
            Check(recipes.Length == 56, "Source recipe count changed");
            foreach (bool french in new[] { false, true })
            {
                var browser = new EncyclopediaBrowser(items, french);
                foreach (var group in recipes.GroupBy(r => r.Recipe.Result))
                {
                    var result = browser.Search(group.Key, ItemSection.All).Single(r => r.Id == group.Key);
                    var facts = browser.Facts(result).Where(f => f.Label == Loc.T("Combination.CreatedFrom", french)).ToArray();
                    Check(facts.Length == group.Count(), "Missing result recipe " + group.Key);
                    foreach (var (material, recipe) in group)
                    {
                        var expected = new[] { recipe.Base, material };
                        var matching = facts.Where(f => f.Links.Select(l => l.ItemId).SequenceEqual(expected)).ToArray();
                        Check(matching.Any(f => (!recipe.Level.HasValue || f.Value.Contains(string.Format(Loc.T("Combination.Level", french), recipe.Level.Value))) &&
                            (!recipe.Grind.HasValue || f.Value.Contains(string.Format(Loc.T("Combination.Grind", french), recipe.Grind.Value)))), "Missing exact reverse requirement " + group.Key);
                    }
                }
                foreach (var result in new[] { "005C00", "010130" })
                    Check(browser.Facts(browser.Search(result, ItemSection.All).Single(r => r.Id == result))
                        .Any(f => f.Label == Loc.T("Combination.CreatedFrom", french) && f.Links.Any(l => l.ItemId == "030E09")), "Missing Star Amplifier return link");
            }
        });
        Run("Final bestiary refresh: preserve expansion, section and page for the same context", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var view = new EnemyEncyclopediaView(enemies, items);
                    T Get<T>(string name) where T : class => view.FindName(name) as T ?? throw new InvalidOperationException("Missing control " + name);
                    var witness = items.Drops.ForEnemy("HILDEBLUE", 1, "Ultimate").First();
                    Check(view.NavigateToEnemy(witness), "Cannot navigate to witness");
                    var section = Get<ComboBox>("EnemyDropSection"); var panel = Get<Expander>("EnemyDropPanel");
                    panel.IsExpanded = true; section.SelectedIndex = 1;
                    var selected = section.SelectedItem;
                    view.RefreshLanguage();
                    Check(panel.IsExpanded && Equals(section.SelectedItem, selected), "Refresh lost drop selection or expansion");
                    var paged = table.Rows.Where(r => r.Reference.IsEnemySource).GroupBy(r => (r.Reference.SourceId, r.Reference.Episode, r.Reference.Difficulty))
                        .FirstOrDefault(g => g.Count() > DropPresentation.PageSize);
                    // Current corpus may have at most 12 references for any one context.
                    if (paged != null)
                    {
                        Check(view.NavigateToEnemy(paged.First().Reference), "Cannot navigate to paged context");
                        section.SelectedIndex = 0; panel.IsExpanded = true;
                        Get<Button>("EnemyDropNext").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        string page = Get<TextBlock>("EnemyDropPage").Text;
                        Check(Get<Button>("EnemyDropPrevious").IsEnabled, "Second page missing");
                        view.RefreshLanguage();
                        Check(Get<TextBlock>("EnemyDropPage").Text == page && panel.IsExpanded, "Refresh lost page");
                    }
                    Check(view.NavigateToEnemy(witness), "Cannot return to witness");
                    Check(!panel.IsExpanded && Equals(section.SelectedItem, witness.SectionId), "Explicit navigation retained obsolete context");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
