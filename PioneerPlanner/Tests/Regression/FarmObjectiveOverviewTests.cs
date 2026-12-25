using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using PioneerPlanner.Services;
using PioneerPlanner.Views;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void FarmObjectiveOverviewTests(string data)
    {
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        var table = new DropTableCatalog(items, enemies);
        var justy = table.Rows.First(r => r.Item.EnglishName.Equals("JUSTY-23ST", StringComparison.OrdinalIgnoreCase)).Item.Id;
        Run("Farm overview: exact global sources, progression and probability ordering, distinct goals", () =>
        {
            var choices = FarmObjectiveCatalog.Items(table, true);
            Check(choices.Length == table.Rows.Select(r => r.Item.Id).Distinct().Count(), "Global picker lost distinct item codes");
            foreach (var choice in choices)
            {
                var expected = table.Rows.Where(r => r.Item.Id == choice.Item.Id).ToArray();
                var actual = FarmObjectiveCatalog.Sources(table, choice.Item.Id);
                Check(actual.Length == expected.Length && actual.ToHashSet().SetEquals(expected), "Global sources changed: " + choice.Item.Id);
                Check(actual.Select(r => FarmObjectiveCatalog.RateGroup(r.Reference)).SequenceEqual(actual.Select(r => FarmObjectiveCatalog.RateGroup(r.Reference)).OrderBy(x => x)), "Mixed incomparable rate types");
                string[] zoneOrder = { "Forest", "Caves", "Mines", "Ruins", "Temple", "Spaceship", "CentralControl", "Seabed", "Tower", "Other" };
                string[] difficultyOrder = { "Normal", "Hard", "VeryHard", "Ultimate" };
                var contexts = actual.Select(r => (FarmObjectiveCatalog.RateGroup(r.Reference), r.Reference.Episode,
                    Array.IndexOf(zoneOrder, r.Zone), Array.IndexOf(difficultyOrder, r.Reference.Difficulty))).ToArray();
                Check(contexts.All(c => c.Item3 >= 0 && c.Item4 >= 0), "Unknown progression context");
                Check(contexts.SequenceEqual(contexts.OrderBy(c => c)), "Progression order reversed");
                var best = FarmObjectiveCatalog.Sources(table, choice.Item.Id, bestRateFirst: true);
                Check(best.Length == actual.Length && best.ToHashSet().SetEquals(actual), "Rate sorting changed references");
                Check(best.Select(r => FarmObjectiveCatalog.RateGroup(r.Reference)).SequenceEqual(actual.Select(r => FarmObjectiveCatalog.RateGroup(r.Reference))), "Rate sorting mixed groups");
                var computed = best.Where(r => FarmObjectiveCatalog.RateGroup(r.Reference) == 0)
                    .Select(r => r.Reference.CalculatedProbability!.Value).Select(p => p.Numerator / p.Denominator).ToArray();
                Check(computed.SequenceEqual(computed.OrderByDescending(x => x)), "Calculated rate order reversed");
                foreach (var section in GameConstants.Sections)
                {
                    Check(FarmObjectiveCatalog.Sources(table, choice.Item.Id, section).SequenceEqual(actual.Where(r => r.Reference.SectionId == section)), "Section filter lost or reordered sources");
                    Check(FarmObjectiveCatalog.Sources(table, choice.Item.Id, section, true).SequenceEqual(best.Where(r => r.Reference.SectionId == section)), "Rate order changed after Section ID filter");
                }
            }
            string[] zoneKeys = { "Forest", "Caves", "Mines", "Ruins", "Temple", "Spaceship", "CentralControl", "Seabed", "Tower" };
            string[] names = { "Forest", "Caves", "Mines", "Ruins", "Temple VR", "Spaceship VR", "Central Control Area", "Seabed", "Control Tower" };
            foreach (bool french in new[] { false, true })
            {
                Check(zoneKeys.Select(z => FarmObjectiveCatalog.ZoneName(z, french)).SequenceEqual(names), "English game area labels changed");
                Check(FarmObjectiveCatalog.ZoneName("Other", french) == (french ? "Autres entrées / à classer" : "Other entries / unclassified"),
                    "Technical fallback must follow the interface language");
            }
            Check(FarmObjectiveCatalog.ZoneName("Other") == Loc.T("Enemies.Zone.Other"), "Active language not used for technical fallback");
            var sources = FarmObjectiveCatalog.Sources(table, justy);
            Check(sources.Length == 53, "JUSTY-23ST must retain all 53 distinct local references");
            Check(sources.Select(r => r.Reference.Episode).Distinct().Count() == 2 && sources.Select(r => r.Reference.Difficulty).Distinct().Count() > 1, "Expected cross-context JUSTY witness missing");
            var collection = new FarmCollection(); collection.SetPriority(justy, true);
            Check(FarmObjectiveCatalog.Objectives(table, collection, false, false).Single().Item.Id == justy, "Pending goal missing");
            collection.SetOwned(justy, true);
            Check(FarmObjectiveCatalog.Objectives(table, collection, true, false).Length == 0 && FarmObjectiveCatalog.Objectives(table, collection, true, true).Single().Item.Id == justy, "Completed goal cannot be recovered");
        });
        Run("Farm overview: WPF independent scope, links, Section ID and completion", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var collection = new FarmCollection(); collection.SetPriority(justy, true);
                    var view = new DropMatrixView(table, collection);
                    static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
                    {
                        if (node is T match) yield return match;
                        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                            foreach (var result in Find<T>(child)) yield return result;
                    }
                    var panel = Find<FarmObjectivesView>(view).Single();
                    Check(panel.Visibility == Visibility.Collapsed, "Overview must start closed");
                    var matrixGrid = Find<DataGrid>(view).Single();
                    var source = matrixGrid.ItemsSource;
                    var button = Find<Button>(view).First(b => b.Content is string t && t == Loc.F("Farm.GoalsButton", 1));
                    button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(panel.Visibility == Visibility.Visible && matrixGrid.Visibility == Visibility.Collapsed, "Global button did not switch view");
                    Check(panel.SelectedId == justy && panel.VisibleSources.SequenceEqual(FarmObjectiveCatalog.Sources(table, justy)), "Global panel inherited zone or difficulty");
                    // The panel has two combo boxes: the item picker, then the optional Section ID.
                    var section = Find<ComboBox>(panel).Last(); section.SelectedIndex = 9;
                    Check(panel.VisibleSources.SequenceEqual(FarmObjectiveCatalog.Sources(table, justy, GameConstants.Sections[8])), "Section selection did not restrict only the global sources");
                    section.SelectedIndex = 0;
                    var bestRate = Find<CheckBox>(panel).Single(c => Equals(c.Content, Loc.T("Farm.GoalsBestRate")));
                    Check(bestRate.IsChecked != true, "Progression must be the default");
                    bestRate.IsChecked = true; bestRate.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(panel.VisibleSources.SequenceEqual(FarmObjectiveCatalog.Sources(table, justy, bestRateFirst: true)), "Rate sort control did not work");
                    bestRate.IsChecked = false; bestRate.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(panel.VisibleSources.SequenceEqual(FarmObjectiveCatalog.Sources(table, justy)), "Progression order not restored");
                    Check(Find<CheckBox>(panel).All(c => c.Foreground is System.Windows.Media.SolidColorBrush brush && brush.Color == (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#EAF4FF")), "Dark theme checkbox foreground missing");
                    Check(Find<ListBox>(panel).Single().ItemContainerStyle != null, "Objective selection style missing");
                    Check(panel.VisibleSources.All(r => Find<TextBlock>(panel).Any(t => t.Text == Loc.T("Drops.Episode") + " " + r.Reference.Episode + " · " + FarmObjectiveCatalog.ZoneName(r.Zone))), "Area labels did not reach rendered view");
                    DropReference? opened = null; view.ItemRequested += r => opened = r;
                    var link = Find<TextBlock>(panel).SelectMany(t => t.Inlines.OfType<Hyperlink>()).First();
                    link.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                    Check(opened?.ItemId == justy, "Global item link lost exact identity");
                    DropReference? enemy = null; view.EnemyRequested += r => enemy = r;
                    var enemyLink = Find<TextBlock>(panel).SelectMany(t => t.Inlines.OfType<Hyperlink>()).Skip(1).First();
                    enemyLink.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                    Check(enemy == panel.VisibleSources.First(r => r.Reference.IsEnemySource).Reference, "Enemy link lost exact context");
                    var owned = Find<CheckBox>(panel).Single(c => Equals(c.Content, Loc.T("Farm.Owned")));
                    owned.IsChecked = true; owned.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(collection.IsOwned(justy) && collection.IsPriority(justy) && panel.VisibleSources.Length == 0, "Completion failed or priority was removed");
                    var showOwned = Find<CheckBox>(panel).Single(c => Equals(c.Content, Loc.T("Farm.GoalsShowOwned")));
                    showOwned.IsChecked = true; showOwned.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(panel.SelectedId == justy && panel.VisibleSources.Length > 0 && owned.IsChecked == true, "Completed objective cannot be managed");
                    owned.IsChecked = false; owned.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(!collection.IsOwned(justy) && collection.IsPriority(justy), "Undo acquisition changed priority");
                    var remove = Find<Button>(panel).Single(b => Equals(b.Content, Loc.T("Farm.PriorityRemove")));
                    remove.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(!collection.IsPriority(justy) && panel.VisibleSources.Length == 0, "Remove did not refresh global list");
                    // Add through the global picker, without changing matrix context.
                    var picker = Find<ComboBox>(panel).First();
                    picker.SelectedIndex = Array.FindIndex(FarmObjectiveCatalog.Items(table, Loc.Language == "fr"), r => r.Item.Id == justy);
                    var add = Find<Button>(panel).Single(b => Equals(b.Content, Loc.T("Farm.PriorityAdd")));
                    add.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(collection.IsPriority(justy) && panel.SelectedId == justy && panel.VisibleSources.Length == 53, "Global add failed");
                    button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Check(panel.Visibility == Visibility.Collapsed && matrixGrid.Visibility == Visibility.Visible && ReferenceEquals(matrixGrid.ItemsSource, source), "Returning rebuilt or changed the unfiltered matrix");
                    Check(!Find<FarmObjectivesView>(new DropMatrixView(table)).Any(), "Read-only matrix got objective overview");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
