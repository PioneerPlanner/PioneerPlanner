using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Services;
using PioneerPlanner.Views;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void DefensiveFilterTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var browser = new EncyclopediaBrowser(catalog, false);
        Run("Defense filters: complete disjoint browsing families", () =>
        {
            foreach (var (section, families, count) in new[] {
                (ItemSection.Armor, browser.ArmorCategories, 53), (ItemSection.Shield, browser.ShieldCategories, 133) })
            {
                var combined = families.SelectMany(c => {
                    var rows = browser.Search(null, section, defense: new DefensiveFilter(Family: c.Defense));
                    Check(rows.Length == c.Count, "Family count"); return rows;
                }).ToArray();
                Check(combined.Length == count && combined.Select(row => row.Id).Distinct().Count() == count, "Families overlap or omit items");
            }
            Check(browser.Search(null, ItemSection.Shield, defense: new DefensiveFilter(Family: DefenseFamily.Merge)).Length == 16, "Merge count");
            Check(browser.Search(null, ItemSection.Armor, defense: new DefensiveFilter(Family: DefenseFamily.Standard)).Length == 24, "Armor standard count");
        });
        Run("Defense filters: independent constraints and conservative availability", () =>
        {
            var filter = new DefensiveFilter(Stars: 11, Class: "RAmar", MaxLevel: 101, Scope: DefenseScope.Documented);
            var rows = browser.Search(null, ItemSection.Armor, defense: filter);
            Check(rows.Any(r => r.Id == "010129") && rows.All(r => r.Armor is { Stars: 11, RequiredLevel: <= 101 } a && a.CanEquip("RAmar") == true && filter.Matches(a)), "Combined armor filter");
            Check(browser.Search("010129", ItemSection.Armor, defense: filter with { MaxLevel = 100 }).Length == 0, "Exact code bypassed level");
            Check(browser.Search(null, ItemSection.Shield, defense: new DefensiveFilter(Scope: DefenseScope.NoOfficialRoute)).Single().Id == "010227", "No official route");
            Check(browser.Search(null, ItemSection.All, defense: filter).Length == 793 && browser.Search(null, ItemSection.Weapon, defense: filter).Length == 305, "Defensive filters leaked");
            Check(browser.Search(null, ItemSection.Armor, new WeaponFilter(Stars: 0)).Length == 53, "Weapon filter leaked");
        });
        Run("Defense sorting: level ascending, values descending, unknowns last", () =>
        {
            foreach (var section in new[] { ItemSection.Armor, ItemSection.Shield })
                foreach (var sort in Enum.GetValues<DefenseSort>().Where(s => s != DefenseSort.Name))
                {
                    var rows = browser.Search(null, section, defense: new DefensiveFilter(Sort: sort));
                    var keys = rows.Select(r => DefensiveFilter.SortValue(DefensiveFilter.Data(r)!, sort)).ToArray();
                    var known = keys.Where(k => k.HasValue).ToArray();
                    Check(keys.Take(known.Length).All(k => k.HasValue) && keys.Skip(known.Length).All(k => !k.HasValue), "Unknowns not last");
                    Check(known.SequenceEqual(sort == DefenseSort.Level ? known.OrderBy(k => k) : known.OrderByDescending(k => k)), "Sort order " + sort);
                    Check(rows.All(r => r.Preview != null), "Sort preview missing");
                }
            var merge = browser.Search(null, ItemSection.Shield, defense: new DefensiveFilter(Family: DefenseFamily.Merge)).First().Shield!;
            Check(DefensiveFilter.SortValue(merge, DefenseSort.MaxDfp) == null && DefensiveFilter.SortValue(merge, DefenseSort.MinDfp) == merge.MinDfp, "Merge inherited range misrepresented");
            var french = new EncyclopediaBrowser(catalog, true);
            Check(french.ArmorCategories[0].Label == Loc.T("Defense.Family.Standard", true), "Localized family");
        });
        Run("Defense view: sidebar, independent filters, reset and language", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var view = new ItemEncyclopediaView(catalog);
                    var categories = (ListBox)view.FindName("CategoryList");
                    var results = (ListBox)view.FindName("Results");
                    var family = (ComboBox)view.FindName("DefenseFamilyFilter");
                    var level = (ComboBox)view.FindName("DefenseLevel");
                    var stars = (ComboBox)view.FindName("DefenseStar");
                    var order = (ComboBox)view.FindName("DefenseOrder");
                    var query = (TextBox)view.FindName("Query");
                    ItemCategory Root(ItemSection section) => categories.Items.Cast<ItemCategory>().Single(c => c.Section == section && !c.IsFamily);
                    void Go(ItemSection section) => categories.SelectedItem = Root(section);
                    Go(ItemSection.Armor);
                    Check(results.Items.Count == 53 && categories.Items.Count == 10, "Armor open");
                    categories.SelectedItem = categories.Items.Cast<ItemCategory>().Single(c => c.Section == ItemSection.Armor && c.Defense == DefenseFamily.Standard);
                    Check(results.Items.Count == 24 && Equals(family.SelectedValue, DefenseFamily.Standard), "Standard family");
                    family.SelectedValue = -1;
                    Check(results.Items.Count == 53, "Clear family independently");
                    family.SelectedValue = DefenseFamily.Standard;
                    Check(view.TryToggleCategory(Root(ItemSection.Armor)) && results.Items.Count == 24 && categories.Items.Count == 8, "Collapse lost filter");
                    level.SelectedValue = 50;
                    order.SelectedValue = DefenseSort.Level;
                    int count = results.Items.Count;
                    Go(ItemSection.Shield);
                    Check(results.Items.Count == 133 && Equals(level.SelectedValue, -1) && categories.Items.Count == 12, "Armor filter leaked");
                    stars.SelectedValue = 10;
                    int shieldCount = results.Items.Count;
                    Go(ItemSection.Armor);
                    Check(results.Items.Count == count && Equals(level.SelectedValue, 50) && Equals(order.SelectedValue, DefenseSort.Level), "Armor filter lost");
                    view.RefreshLanguage();
                    Check(results.Items.Count == count && Equals(level.SelectedValue, 50), "Language refresh lost filters");
                    Go(ItemSection.Shield);
                    Check(results.Items.Count == shieldCount && Equals(stars.SelectedValue, 10), "Shield filter lost");
                    query.Text = "010227";
                    ((Button)view.FindName("ResetWeapons")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(query.Text == "010227" && results.Items.Count == 1 && Equals(stars.SelectedValue, -1), "Reset did not preserve query");
                    query.Clear();
                    Go(ItemSection.Weapon);
                    Check(results.Items.Count == 305, "Defense filter leaked to weapons");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw new InvalidOperationException("Defensive filter view check failed", failure);
        });
    }
}
