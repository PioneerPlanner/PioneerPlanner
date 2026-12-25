using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void ClassMatrixTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        Run("Class matrix: all 12 classes, encoded requirements and unknown data", () =>
        {
            var browser = new EncyclopediaBrowser(catalog, false);
            var rows = browser.Search(null, ItemSection.All).Where(EquipmentEligibility.Supports).ToArray();
            Check(rows.Length == 491, "Equipment scope");
            foreach (var row in rows)
            foreach (string name in GameConstants.Classes)
            {
                bool? allowed = row.Weapon is { } w ? w.CanEquip(name) : DefensiveFilter.Data(row)?.CanEquip(name);
                var expected = allowed == true ? EligibilityState.Met : allowed == false ? EligibilityState.Unmet : EligibilityState.Unknown;
                Check(EquipmentEligibility.ClassState(row, name) == expected, "Matrix mismatch " + row.Id + "/" + name);
                Check(EquipmentEligibility.Evaluate(row, new EquipmentProfile(name, null, null, null, null))
                    .Conditions.Single(c => c.Key == "Class").State == expected, "Checker mismatch " + row.Id + "/" + name);
            }
            var frozen = rows.Single(r => r.Id == "004500");
            Check(GameConstants.Classes.Where(c => EquipmentEligibility.ClassState(frozen, c) == EligibilityState.Met)
                .SequenceEqual(new[] { "RAmar", "RAmarl", "RAcast", "RAcaseal" }), "Frozen Shooter classes");
            Check(GameConstants.Classes.All(c => EquipmentEligibility.ClassState(rows.Single(r => r.Id == "01023B"), c) == EligibilityState.Met), "Anti Merge classes");
            using var missing = JsonDocument.Parse("{}");
            var item = new EncyclopediaItem("0101FF", "armor", 501, "Test", "Test", false, missing.RootElement);
            var incomplete = new ItemRow(item, ItemSection.Armor, "Test", null, null, Armor: new ArmorData(item, new EquipmentTables()));
            Check(GameConstants.Classes.All(c => EquipmentEligibility.ClassState(incomplete, c) == EligibilityState.Unknown), "Unknown data must not become incompatible");
            foreach (bool french in new[] { true, false })
            {
                foreach (var (key, group) in new[] { ("Items.Code", "Identity"), ("Weapon.Required", "Requirements"),
                    ("Armor.Dfp", "Stats"), ("Weapon.Special", "Effects"), ("Defense.Recipe", "Combinations"), ("Items.Description", "Description") })
                    Check(ItemDetailGroupDescription.GroupKey(new ItemFact(Loc.T(key, french), "sample"), french) == group, "Wrong detail group " + key);
                Check(ItemDetailGroupDescription.GroupKey(new ItemFact("EFR", "—"), french) == "Resists", "Unknown resistance lost its group");
                foreach (string group in ItemDetailGroupDescription.Order)
                    Check(Loc.T("Items.DetailGroup." + group, french) != "Items.DetailGroup." + group, "Missing group translation " + group);
            }
            foreach (string key in new[] { "Legend", "Met", "Unmet", "Unknown" })
            {
                string full = "Equip.Matrix." + key;
                Check(Loc.T(full, true) != full && Loc.T(full, false) != full, "Missing localization " + full);
            }
        });
        Run("Class matrix: WPF read-only layout, refresh and scope", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var view = new ItemEncyclopediaView(catalog);
                    var query = (TextBox)view.FindName("Query");
                    var grid = (UniformGrid)view.FindName("ClassMatrix");
                    var panel = (StackPanel)view.FindName("ClassMatrixPanel");
                    Check(view.FindName("EligibilityClass") == null && view.FindName("EligibilityPanel") == null, "Manual checker removed");
                    var facts = (ItemsControl)view.FindName("Facts");
                    query.Text = "004500";
                    Check(panel.Visibility == Visibility.Visible && grid.Rows == 3 && grid.Columns == 4, "Visible 3x4 grid");
                    Border[] Tiles() => grid.Children.Cast<Border>().ToArray();
                    Border Tile(string name) => Tiles().Single(b => (string)b.Tag == name);
                    string Label(Border tile) => ((TextBlock)((Viewbox)tile.Child).Child).Text;
                    Check(Tiles().Select(b => (string)b.Tag).SequenceEqual(GameConstants.Classes), "Class order");
                    Check(Label(Tile("HUmar")) == "× HUmar" && Label(Tile("RAmar")) == "RAmar", "Distinct visual states");
                    Check(Tiles().All(b => !b.Focusable), "Tiles are not interactive controls");
                    Check(!facts.Items.Cast<ItemFact>().Any(f => f.Label == Loc.T("Weapon.Classes")), "Redundant class text");
                    var browser = new EncyclopediaBrowser(catalog, Loc.Language == "fr");
                    void CheckFacts(string id)
                    {
                        var row = browser.Search(id, ItemSection.All).Single(r => r.Id == id);
                        var expected = browser.Facts(row).Where(f => f.Label != Loc.T("Weapon.Classes")).ToArray();
                        Check(((ItemFact[])facts.ItemsSource).SequenceEqual(expected), "Equipment requirements or other facts changed " + id);
                        var actual = facts.Items.Cast<ItemFact>().ToArray();
                        Check(actual.Length == expected.Length && expected.All(f => actual.Count(a => a == f) == expected.Count(e => e == f)),
                            "Grouping lost or duplicated a fact " + id);
                        var groups = System.Windows.Data.CollectionViewSource.GetDefaultView(facts.ItemsSource).Groups;
                        Check(groups != null && groups.Count > 1, "Missing detail groups " + id);
                        foreach (var group in groups!.Cast<System.Windows.Data.CollectionViewGroup>())
                            Check(group.Items.Cast<ItemFact>().All(f => group.Name.Equals(Loc.T("Items.DetailGroup." + ItemDetailGroupDescription.GroupKey(f, Loc.Language == "fr")))),
                                "Incorrect group membership " + id);
                    }
                    CheckFacts("004500");
                    view.RefreshLanguage();
                    Check(Label(Tile("HUmar")) == "× HUmar" && Label(Tile("RAmar")) == "RAmar", "Refresh preserves compatibility");
                    CheckFacts("004500");
                    query.Text = "01023B";
                    Check(Tiles().All(b => Label(b) == (string)b.Tag), "Refresh compatibility for next item");
                    CheckFacts("01023B");
                    query.Text = "030000";
                    Check(panel.Visibility == Visibility.Collapsed && grid.Children.Count == 0, "Non-equipment must not show stale tiles");
                    query.Text = "004500";
                    Check(grid.Children.Count == 12 && Label(Tile("HUmar")) == "× HUmar", "Return to equipment");
                    query.Text = "no-match-for-class-matrix";
                    Check(panel.Visibility == Visibility.Collapsed && grid.Children.Count == 0, "Empty selection clears matrix");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw new InvalidOperationException("Class matrix WPF check failed", failure);
        });
    }
}
