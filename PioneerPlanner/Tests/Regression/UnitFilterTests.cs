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
    private static void UnitFilterTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var browser = new EncyclopediaBrowser(catalog, false);
        Run("Unit filters: disjoint families and counts", () =>
        {
            Check(browser.UnitCategories.Select(c => c.Count).SequenceEqual(new[] {33,18,9,3,3,6}), "Unit family counts");
            var rows = browser.UnitCategories.SelectMany(c => browser.Search(null, ItemSection.Unit, units: new UnitFilter(Family: c.UnitFamily))).ToArray();
            Check(rows.Length == 72 && rows.Select(r => r.Id).Distinct().Count() == 72, "Unit groups overlap or omit items");
            Check(browser.Search(null, ItemSection.Unit, units: new UnitFilter(Family: "Battle")).Length == 3, "Battle count");
        });
        Run("Unit filters: combined constraints and category isolation", () =>
        {
            var f = new UnitFilter("Stats", 11, UnitScope.Documented);
            var rows = browser.Search(null, ItemSection.Unit, units: f);
            Check(rows.Any(r => r.Id == "010320") && rows.All(r => f.Matches(r.Unit!)), "Combined constraints");
            Check(browser.Search("010341", ItemSection.Unit, units: f).Length == 0, "Exact code bypassed family");
            Check(browser.Search(null, ItemSection.All, units: f).Length == 793 && browser.Search(null, ItemSection.Weapon, units: f).Length == 305, "Units leaked");
            Check(browser.Search(null, ItemSection.Unit, new WeaponFilter(Stars: 0), new DefensiveFilter(MaxLevel: 1)).Length == 72, "Other filters leaked");
            Check(browser.Search(null, ItemSection.Unit, units: new UnitFilter(Scope: UnitScope.Documented)).Length == 72, "Documented count");
            Check(browser.Search(null, ItemSection.Unit, units: new UnitFilter(Scope: UnitScope.Uncertain)).Length == 0, "Uncertain base models remain");
        });
        Run("Unit sorts: comparable values, fractional ATA and unknowns last", () =>
        {
            foreach (var sort in Enum.GetValues<UnitSort>().Where(s => s != UnitSort.Name))
            {
                var rows = browser.Search(null, ItemSection.Unit, units: new UnitFilter(Sort: sort));
                var keys = rows.Select(r => UnitFilter.SortValue(r.Unit!, sort)).ToArray();
                var known = keys.Where(k => k.HasValue).ToArray();
                Check(known.Length > 0 && keys.Take(known.Length).All(k => k.HasValue) && keys.Skip(known.Length).All(k => !k.HasValue), "Unknowns not last " + sort);
                Check(known.SequenceEqual(UnitFilter.Ascending(sort) ? known.OrderBy(k => k) : known.OrderByDescending(k => k)), "Order " + sort);
                Check(Loc.T("Unit.Sort." + sort, true) != "Unit.Sort." + sort && Loc.T("Unit.Sort." + sort, false) != "Unit.Sort." + sort, "Sort translation");
            }
            var battle = browser.Search(null, ItemSection.Unit, units: new UnitFilter(Sort: UnitSort.Battle));
            Check(battle[0].Id == "010341" && battle[0].Preview!.Contains("30 %"), "Battle sort");
            var hp = browser.Search(null, ItemSection.Unit, units: new UnitFilter(Sort: UnitSort.HpRecovery));
            Check(hp[0].Id == "010335" && hp[0].Preview!.Contains("8 s") && hp.Take(3).All(r => r.Unit!.Stat == 15), "HP interval sort");
            var ata = browser.Search("01031E", ItemSection.Unit, units: new UnitFilter(Sort: UnitSort.ATA)).Single();
            Check(UnitFilter.SortValue(ata.Unit!, UnitSort.ATA) == 0.5m, "Fractional ATA lost");
        });
        Run("Unit view: sidebar, filters, reset and language", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var view = new ItemEncyclopediaView(catalog);
                    var categories = (ListBox)view.FindName("CategoryList");
                    var results = (ListBox)view.FindName("Results");
                    var family = (ComboBox)view.FindName("UnitFamilyFilter");
                    var stars = (ComboBox)view.FindName("UnitStar");
                    var access = (ComboBox)view.FindName("UnitAccess");
                    var order = (ComboBox)view.FindName("UnitOrder");
                    var query = (TextBox)view.FindName("Query");
                    ItemCategory Root(ItemSection section) => categories.Items.Cast<ItemCategory>().Single(c => c.Section == section && !c.IsFamily);
                    categories.SelectedItem = Root(ItemSection.Unit);
                    Check(results.Items.Count == 72 && categories.Items.Count == 14, "Units open");
                    Check(Equals(family.SelectedValue, string.Empty) && Equals(stars.SelectedValue, -1), "Typed all choices");
                    // Exercise every family via both the sidebar (repopulates the combo)
                    // and SelectedValue (WPF lookup), including the unrestricted choice.
                    foreach (var group in browser.UnitCategories)
                    {
                        string key = group.UnitFamily!;
                        categories.SelectedItem = categories.Items.Cast<ItemCategory>().Single(c => c.UnitFamily == key);
                        Check(Equals(family.SelectedValue, key) && results.Items.Count == group.Count, "Sidebar family " + key);
                        family.SelectedValue = string.Empty;
                        Check(results.Items.Count == 72 && (categories.SelectedItem as ItemCategory)?.UnitFamily == null, "All families after sidebar " + key);
                        family.SelectedValue = key;
                        Check(results.Items.Count == group.Count && (categories.SelectedItem as ItemCategory)?.UnitFamily == key, "Combo family " + key);
                        family.SelectedValue = string.Empty;
                        Check(results.Items.Count == 72, "Clear combo family " + key);
                    }
                    categories.SelectedItem = categories.Items.Cast<ItemCategory>().Single(c => c.UnitFamily == "Battle");
                    Check(results.Items.Count == 3 && Equals(family.SelectedValue, "Battle"), "Sidebar family");
                    family.SelectedValue = "Resistance";
                    Check(results.Items.Count == 18 && (categories.SelectedItem as ItemCategory)?.UnitFamily == "Resistance", "Family sync");
                    Check(view.TryToggleCategory(Root(ItemSection.Unit)) && categories.Items.Count == 8 && results.Items.Count == 18, "Collapse lost filter");
                    stars.SelectedValue = 11;
                    order.SelectedValue = UnitSort.EFR;
                    int count = results.Items.Count;
                    categories.SelectedItem = Root(ItemSection.Armor);
                    Check(results.Items.Count == 53, "Unit filters leaked into armor");
                    categories.SelectedItem = Root(ItemSection.Unit);
                    Check(results.Items.Count == count && Equals(stars.SelectedValue, 11) && Equals(order.SelectedValue, UnitSort.EFR), "Unit state lost");
                    view.RefreshLanguage();
                    Check(results.Items.Count == count && Equals(family.SelectedValue, "Resistance"), "Language refresh lost state");
                    query.Text = "010341";
                    ((Button)view.FindName("ResetWeapons")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(results.Items.Count == 1 && query.Text == "010341" && Equals(family.SelectedValue, string.Empty), "Reset did not preserve query");
                    query.Clear();
                    Check(results.Items.Count == 72, "Reset did not restore all Units");
                    access.SelectedValue = UnitScope.Documented;
                    Check(results.Items.Count == 72, "Documented models in WPF");
                    access.SelectedValue = UnitScope.Uncertain;
                    Check(results.Items.Count == 0 && results.SelectedItem == null, "Empty uncertain filter");
                    view.RefreshLanguage();
                    Check(results.Items.Count == 0 && Equals(access.SelectedValue, UnitScope.Uncertain), "Empty scope lost on language refresh");
                    access.SelectedValue = UnitScope.All;
                    Check(results.Items.Count == 72 && results.SelectedItem != null, "Restore list after empty scope");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw new InvalidOperationException("Unit filter view check failed", failure);
        });
    }
}
