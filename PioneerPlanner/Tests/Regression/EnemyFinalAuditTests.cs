using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void EnemyFinalAuditTests(string data)
    {
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        Run("Enemy final audit: all aliases, zone order and context search isolation", () =>
        {
            int contexts = 0;
            foreach (int episode in new[] { 1, 2 })
            foreach (var difficulty in EnemyCatalog.Difficulties)
            {
                var baseline = enemies.Browse(episode, difficulty, null);
                foreach (var enemy in baseline)
                {
                    foreach (var name in new[] { enemy.Name, enemy.UltimateName }.Distinct())
                    {
                        string query = " " + name.ToUpperInvariant() + " ";
                        var expected = baseline.Where(e => e.Name.Contains(name, StringComparison.OrdinalIgnoreCase) ||
                            e.UltimateName.Contains(name, StringComparison.OrdinalIgnoreCase)).Select(e => e.Id);
                        var actual = enemies.Browse(episode, difficulty, query).Select(e => e.Id).ToArray();
                        Check(actual.Contains(enemy.Id) && actual.SequenceEqual(expected), "Alias or zone order mismatch: " + enemy.Id);
                    }
                    contexts++;
                }
                Check(baseline.All(e => e.Episodes.Contains(episode)), "Episode isolation lost");
            }
            Check(contexts == 492, "Alias context coverage changed");
        });
        Run("Enemy final audit: WPF complete rows, Section ID filters and empty search", () =>
        {
            var largest = enemies.Definitions.SelectMany(e => e.Episodes.SelectMany(ep => EnemyCatalog.Difficulties
                .Select(d => items.Drops.ForEnemy(e.Id, ep, d))))
                .OrderByDescending(rows => rows.Count).First();
            Check(largest.Count == 10, "Maximum local enemy drop count changed");
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var view = new EnemyEncyclopediaView(enemies, items);
                    T Get<T>(string name) where T : class => (T)view.FindName(name);
                    // Verify the visible weakness labels, including ties and the high-minimum case.
                    view.RestoreDisplay(new EnemyDisplaySettings(1, 1, "Ultimate", "Offline"));
                    var enemyList = Get<ListBox>("EnemyList");
                    var weaknessRows = Get<StackPanel>("WeaknessRows");
                    foreach (var id in new[] { "AL_RAPPY", "CANANE", "BARBAROUS_WOLF", "BULCLAW", "DARK_GUNNER", "VOL_OPT_CORE" })
                    {
                        var entry = enemyList.Items.Cast<EnemyEncyclopediaView.ListEntry>().Single(e => e.Definition.Id == id);
                        enemyList.SelectedItem = entry;
                        var keys = enemies.WeakestElements(entry.Definition, 1, "Offline", "Ultimate");
                        Check(keys != null && keys.Count > 0, "Weakness witness missing: " + id);
                        int minimum = enemies.Value(entry.Definition, 1, "Offline", "Ultimate", keys![0], true)!.Value;
                        var expectedKeys = minimum >= 100 ? Array.Empty<string>() : keys!.ToArray();
                        var rows = weaknessRows.Children.OfType<StackPanel>().ToArray();
                        Check(rows.Length == expectedKeys.Length, "Wrong weakness row count: " + id);
                        for (int i = 0; i < rows.Length; i++)
                        {
                            string key = expectedKeys[i];
                            var labels = rows[i].Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().ToArray();
                            Check(labels[0].Text == key + " · " + minimum && Equals(labels[0].ToolTip, Loc.T("Enemies.Element." + key)),
                                "Weakness abbreviation or tooltip changed: " + key);
                            string techniques = key switch { "EFR" => "Foie · Gifoie · Rafoie", "EIC" => "Barta · Gibarta · Rabarta", _ => "Zonde · Gizonde · Razonde" };
                            Check(labels.Length == 2 && labels[1].Text == techniques, "Weakness technique names changed: " + key);
                        }
                    }
                    Check(view.NavigateToEnemy(largest[0]), "Cannot navigate to enemy with ten references");
                    var resistanceRows = Get<StackPanel>("ResistGrid").Children.OfType<Grid>().ToArray();
                    Check(resistanceRows.Length == EnemyCatalog.ResistKeys.Count, "Wrong resistance row count");
                    for (int i = 0; i < resistanceRows.Length; i++)
                    {
                        string key = EnemyCatalog.ResistKeys[i];
                        var label = resistanceRows[i].Children.OfType<TextBlock>().Single(t => Grid.GetColumn(t) == 1);
                        Check(label.Text == key && Equals(label.ToolTip, Loc.T("Enemies.Element." + key)),
                            "Resistance abbreviation or localized explanation changed: " + key);
                    }
                    var navigable = new EncyclopediaBrowser(items, false).Search(null, ItemSection.All)
                        .Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
                    DropReference? clicked = null;
                    view.ItemRequested += reference => clicked = reference;
                    var filter = Get<ComboBox>("EnemyDropSection");
                    var panel = Get<StackPanel>("EnemyDropRows");
                    var next = Get<Button>("EnemyDropNext");
                    var previous = Get<Button>("EnemyDropPrevious");
                    var count = Get<TextBlock>("EnemyDropCount");
                    foreach (var section in largest.Select(r => r.SectionId).Distinct().Prepend(string.Empty))
                    {
                        filter.SelectedIndex = section.Length == 0 ? 0 : filter.Items.IndexOf(section);
                        Check(filter.SelectedIndex >= 0, "Missing section option");
                        var expected = largest.Where(r => section.Length == 0 || r.SectionId == section)
                            .OrderBy(r => DropPresentation.SectionOrder(r.SectionId))
                            .ThenBy(r => items.Find(r.ItemId)?.Name(Loc.Language == "fr") ?? r.ItemId, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(r => r.ItemId, StringComparer.Ordinal).ThenBy(r => r.Fraction, StringComparer.Ordinal).ToArray();
                        int pages = DropPresentation.PageCount(expected.Length);
                        Check(count.Text == Loc.F("Drops.FilteredCount", expected.Length, largest.Count), "Wrong filtered count");
                        for (int page = 0; page < pages; page++)
                        {
                            var actual = panel.Children.OfType<Border>().Select(b => (Grid)b.Child).ToArray();
                            var slice = expected.Skip(page * DropPresentation.PageSize).Take(DropPresentation.PageSize).ToArray();
                            Check(actual.Length == slice.Length, "Wrong page size");
                            for (int i = 0; i < slice.Length; i++)
                            {
                                var row = actual[i]; var drop = slice[i];
                                var rate = row.Children.OfType<TextBlock>().Single(t => Grid.GetColumn(t) == 2);
                                var name = row.Children.OfType<TextBlock>().Single(t => Grid.GetColumn(t) == 1);
                                // Clickable labels are stored in Hyperlink/Run inlines, not as plain TextBlock.Text.
                                var links = name.Inlines.OfType<Hyperlink>().ToArray();
                                string expectedName = items.Find(drop.ItemId)?.Name(Loc.Language == "fr") ?? drop.ItemId;
                                string context = $"item {drop.ItemId}, section {drop.SectionId}, page {page + 1}, row {i + 1}";
                                Check(links.Length == (navigable.Contains(drop.ItemId) ? 1 : 0), "Wrong link availability: " + context);
                                string actualName = links.Length == 1 ? string.Concat(links[0].Inlines.OfType<Run>().Select(run => run.Text)) : name.Text;
                                Check(actualName == expectedName, $"Wrong item on page: {context}; expected '{expectedName}', got '{actualName}'");
                                if (links.Length == 1)
                                {
                                    Check((links[0].ToolTip as string) == Loc.T("Drops.OpenItem") + " — " + drop.ItemId, "Wrong link identity: " + context);
                                    clicked = null;
                                    links[0].RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, links[0]));
                                    Check(clicked == drop, "Wrong clicked drop: " + context);
                                }
                                else
                                {
                                    Check((name.ToolTip as string) == Loc.T("Drops.LinkUnavailable") + " — " + drop.ItemId, "Wrong unlinked item identity: " + context);
                                }
                                Check(rate.Text == drop.DisplayRate && (string)rate.ToolTip == drop.DisplayRateNote, "Wrong rate on page");
                                Check(row.Children.OfType<FrameworkElement>().Any(e => e.ToolTip as string == drop.SectionId), "Wrong Section ID on page");
                            }
                            Check(previous.IsEnabled == (page > 0) && next.IsEnabled == (page + 1 < pages), "Wrong pager state");
                            if (next.IsEnabled) next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, next));
                        }
                    }
                    Get<TextBox>("SearchBox").Text = "no-such-enemy-final-audit";
                    Check(Get<ListBox>("EnemyList").Items.Count == 0 && Get<StackPanel>("DetailBody").Visibility == Visibility.Collapsed, "Stale details after empty search");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
