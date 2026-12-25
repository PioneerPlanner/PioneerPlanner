using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using PioneerPlanner.Services;
using PioneerPlanner.Views;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void FarmCollectionTests(string data)
    {
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        var table = new DropTableCatalog(items, enemies);
        var frozen = table.Rows.First(r => r.Item.EnglishName.Equals("FROZEN SHOOTER", StringComparison.OrdinalIgnoreCase)).Item.Id;
        var agitos = items.All.Where(i => i.EnglishName.Equals("AGITO", StringComparison.OrdinalIgnoreCase)).Select(i => i.Id).Distinct().ToArray();
        Run("Farm collection: canonical identity, atomic persistence and conflict protection", () =>
        {
            var root = Path.Combine(Path.GetTempPath(), "PP-Farm-" + Guid.NewGuid().ToString("N"));
            try
            {
                var saves = Path.Combine(root, "Saves"); Directory.CreateDirectory(saves);
                var roster = Path.Combine(saves, "characters.json"); File.WriteAllText(roster, "[]");
                var before = File.ReadAllBytes(roster);
                var path = Path.Combine(saves, "collection-v1.json");
                var collection = new FarmCollection(root); var stale = new FarmCollection(root);
                Check(collection.LoadError == null && collection.Count == 0 && !File.Exists(path), "Missing collection not empty");
                int changes = 0; collection.Changed += _ => changes++;
                collection.SetOwned(frozen.ToLowerInvariant(), true);
                collection.SetOwned(frozen, true);
                Check(changes == 1 && collection.Count == 1 && table.Rows.Count(r => r.Item.Id == frozen) > 1, "Duplicate notification or missing witness");
                Check(table.Rows.Where(r => r.Item.Id == frozen).All(r => collection.IsOwned(r.Reference.ItemId)), "Same item not synchronized");
                Check(agitos.Length >= 2, "Same-name variant witness missing");
                var original = File.ReadAllBytes(path);
                Throws<InvalidOperationException>(() => stale.SetOwned(agitos[0], true));
                Check(stale.Count == 0 && File.ReadAllBytes(path).SequenceEqual(original), "Stale write changed state or bytes");
                collection.SetOwned(agitos[0], true);
                Check(!collection.IsOwned(agitos[1]), "Same-name variants merged");
                collection.SetOwned("020000", true);
                Check(collection.IsOwned("0200"), "Packed MAG identity not normalized");
                var reopened = new FarmCollection(root);
                Check(reopened.LoadError == null && reopened.Count == 3 && reopened.IsOwned(frozen) && reopened.IsOwned(agitos[0]), "Restart lost marks");
                reopened.SetOwned(frozen, false);
                Check(!new FarmCollection(root).IsOwned(frozen) && File.ReadAllBytes(roster).SequenceEqual(before), "Uncheck did not persist or roster changed");
                var last = File.ReadAllBytes(path);
                using (ProfileWriteLock.Acquire(saves, "collection.write.lock"))
                    Throws<IOException>(() => reopened.SetOwned(frozen, true));
                Check(!reopened.IsOwned(frozen) && File.ReadAllBytes(path).SequenceEqual(last), "Failed write changed collection");
                foreach (string invalid in new[] { "[", "null", "{\"Version\":2,\"Owned\":[]}", "{\"Version\":1,\"Owned\":[\"bad\"]}", "{\"Version\":1,\"Owned\":[\"0200\",\"020000\"]}" })
                {
                    File.WriteAllText(path, invalid); var corrupt = new FarmCollection(root);
                    Check(corrupt.LoadError != null, "Invalid collection accepted");
                    Throws<InvalidOperationException>(() => corrupt.SetOwned(frozen, true));
                    Check(File.ReadAllText(path) == invalid, "Invalid collection overwritten");
                }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
        Run("Farm collection: distinct progress and status filters preserve original matrix", () =>
        {
            var collection = new FarmCollection();
            var rows = table.Matrix(1, "Ultimate", "Forest");
            var references = rows.SelectMany(r => r.Cells.SelectMany(c => c)).ToArray();
            var total = references.Select(r => r.Item.Id).Distinct().Count();
            Check(total < references.Length, "Repeated drop witness missing");
            Check(CollectionProgress.Count(references, collection) == new CollectionProgress(0, total), "Initial count");
            collection.SetOwned(frozen, true);
            Check(CollectionProgress.Count(references, collection) == new CollectionProgress(1, total), "Duplicate items counted as progress");
            Check(CollectionProgress.Count(table.Rows, collection).Owned == 1, "Global progress counts references instead of objects");
            var owned = CollectionProgress.Filter(rows, collection, CollectionFilter.Owned);
            var missing = CollectionProgress.Filter(rows, collection, CollectionFilter.Missing);
            var a = owned.SelectMany(r => r.Cells.SelectMany(c => c)).ToArray();
            var b = missing.SelectMany(r => r.Cells.SelectMany(c => c)).ToArray();
            Check(a.Length > 1 && a.All(r => r.Item.Id == frozen) && b.All(r => r.Item.Id != frozen), "Status filter incorrect");
            Check(a.Length + b.Length == references.Length && a.Concat(b).ToHashSet().SetEquals(references), "Filter lost references");
            Check(owned.Concat(missing).All(r => r.Cells.Count == 10 && r.Cells.Any(c => c.Count > 0)), "Status filter removed columns or left empty source rows");
            Check(ReferenceEquals(CollectionProgress.Filter(rows, collection, CollectionFilter.All), rows), "All filter changed matrix");
            Check(CollectionProgress.Count(Array.Empty<DropTableRow>(), collection).Percent == 0, "Empty percentage invalid");
            collection.SetOwned(frozen, false);
            Check(CollectionProgress.Filter(rows, collection, CollectionFilter.Owned).Length == 0, "Uncheck not reflected in filter");
            foreach (var key in new[] { "Farm.Collection", "Farm.Status", "Farm.Status.All", "Farm.Status.Owned", "Farm.Status.Missing", "Farm.ProgressValue", "Farm.ProgressSummary" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing translation: " + key);
        });
        Run("Farm collection: WPF synchronized marks, uncheck and independent item variants", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var collection = new FarmCollection();
                    var workspace = new DropTableWorkspace(table, collection);
                    var tabs = (TabControl)workspace.Content;
                    var matrix = (DropMatrixView)((TabItem)tabs.Items[0]).Content;
                    var detail = new DropTableView(table); // Exercise the retained read-only view independently.
                    var collectionView = (DropMatrixView)((TabItem)tabs.Items[1]).Content;
                    Check(tabs.Items.Count == 2 && tabs.SelectedIndex == 0, "Expected two independent tabs");
                    static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
                    {
                        if (node is T match) yield return match;
                        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                            foreach (var found in Find<T>(child)) yield return found;
                    }
                    var row = table.Matrix(1, "Ultimate", "Forest").First(r => r.Cells.Count(c => c.Any(x => x.Item.Id == frozen)) >= 2);
                    var plain = matrix.BuildVisual(row);
                    var visual = collectionView.BuildVisual(row);
                    var checks = visual.Cells.SelectMany(c => Find<CheckBox>(c)).Where(c => AutomationProperties.GetName(c).EndsWith("(" + frozen + ")", StringComparison.Ordinal)).ToArray();
                    Check(checks.Length >= 2 && checks.All(c => c.IsChecked == false), "Missing initial marks");
                    Find<TextBox>(detail).Single().Text = frozen;
                    Check(!plain.Cells.SelectMany(c => Find<CheckBox>(c)).Any() && !Find<CheckBox>(detail).Any(), "Read-only tabs contain collection marks");
                    int first = Array.FindIndex(row.Cells.ToArray(), c => c.Any(x => x.Item.Id == frozen)) + 1;
                    var firstCell = (Border)visual.Cells[first];
                    var plainCell = (Border)plain.Cells[first];
                    string plainColor = plainCell.Background.ToString();
                    checks[0].IsChecked = true; checks[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(collection.IsOwned(frozen) && checks.All(c => c.IsChecked == true), "Mark not shared across collection cells");
                    Check(firstCell.Background.ToString() == "#FF232932", "Completed cell not grey");
                    Check(plainCell.Background.ToString() == plainColor, "Read-only matrix changed color");
                    checks[1].IsChecked = false; checks[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(!collection.IsOwned(frozen) && checks.All(c => c.IsChecked == false), "Uncheck not shared");
                    Check(firstCell.Background.ToString() != "#FF232932", "Section ID color not restored");
                    collection.SetOwned(frozen, true); workspace.RefreshLanguage(); detail.RefreshLanguage();
                    var refreshed = collectionView.BuildVisual(row).Cells.SelectMany(c => Find<CheckBox>(c)).Where(c => AutomationProperties.GetName(c).EndsWith("(" + frozen + ")", StringComparison.Ordinal)).ToArray();
                    Check(refreshed.Length == checks.Length && refreshed.All(c => c.IsChecked == true), "Language refresh lost marks");
                    Check(!matrix.BuildVisual(row).Cells.SelectMany(c => Find<CheckBox>(c)).Any() && !Find<CheckBox>(detail).Any(), "Language refresh introduced read-only marks");
                    tabs.SelectedIndex = 1; tabs.SelectedIndex = 0;
                    Check(ReferenceEquals(((TabItem)tabs.Items[1]).Content, collectionView), "Collection state recreated on navigation");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
        Run("Farm collection: independent box entry backgrounds and acquired badges", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var collection = new FarmCollection();
                    var view = new DropMatrixView(table, collection);
                    var row = table.Matrix(1, "Ultimate", "Forest").First(r => !r.Source.IsEnemySource &&
                        r.Cells.Any(c => c.Select(x => x.Item.Id).Distinct().Count() >= 2));
                    int col = Array.FindIndex(row.Cells.ToArray(), c => c.Select(x => x.Item.Id).Distinct().Count() >= 2);
                    var model = row.Cells[col];
                    var cell = (Border)view.BuildVisual(row).Cells[col + 1];
                    var entries = ((StackPanel)cell.Child).Children.OfType<Border>().Where(b => b.Child is StackPanel).ToArray();
                    Check(entries.Length == model.Count, "Each box drop needs its own visual entry");
                    int second = Array.FindIndex(model.ToArray(), x => x.Item.Id != model[0].Item.Id);
                    string normal = cell.Background.ToString();
                    const string muted = "#FF232932";
                    Check(entries.All(e => e.Background.ToString() == normal), "Missing drops have wrong background");
                    static CheckBox Box(Border e) => ((StackPanel)e.Child).Children.OfType<CheckBox>().Single();
                    static StackPanel Status(Border e) => (StackPanel)Box(e).Content;
                    static TextBlock Rate(Border e) => (TextBlock)Status(e).Children[0];
                    static Border Badge(Border e) => (Border)Status(e).Children[1];
                    collection.SetOwned(model[0].Item.Id, true);
                    Check(entries[0].Background.ToString() == muted && entries[second].Background.ToString() == normal && cell.Background.ToString() == normal,
                        "Mixed box grey must be limited to acquired entries");
                    Check(Box(entries[0]).IsChecked == true && Rate(entries[0]).Visibility == Visibility.Collapsed && Badge(entries[0]).Visibility == Visibility.Visible,
                        "Acquired status not visible");
                    Check(((TextBlock)Badge(entries[0]).Child).Text == "✓ " + Loc.T("Farm.Owned"), "Status not localized");
                    Check(Box(entries[second]).IsChecked == false && Rate(entries[second]).Visibility == Visibility.Visible && Badge(entries[second]).Visibility == Visibility.Collapsed,
                        "Missing drop lost its rate or gained a badge");
                    foreach (var item in model) collection.SetOwned(item.Item.Id, true);
                    Check(cell.Background.ToString() == muted && entries.All(e => e.Background.ToString() == muted), "Completed box not fully grey");
                    collection.SetOwned(model[0].Item.Id, false);
                    Check(cell.Background.ToString() == normal && entries[0].Background.ToString() == normal && entries[second].Background.ToString() == muted,
                        "Unchecking must restore only matching items");
                    Check(Rate(entries[0]).Visibility == Visibility.Visible && Rate(entries[0]).Text == model[0].Reference.DisplayRate && Badge(entries[0]).Visibility == Visibility.Collapsed,
                        "Original rate not restored");
                    var plain = (Border)new DropMatrixView(table).BuildVisual(row).Cells[col + 1];
                    Check(plain.Background.ToString() == normal && !((StackPanel)plain.Child).Children.OfType<CheckBox>().Any(), "Read-only box changed");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
        Run("Farm objectives: v1 compatibility, exact identity, atomic persistence and pending filters", () =>
        {
            var root = Path.Combine(Path.GetTempPath(), "PP-Goals-" + Guid.NewGuid().ToString("N"));
            try
            {
                var saves = Path.Combine(root, "Saves"); Directory.CreateDirectory(saves);
                var path = Path.Combine(saves, "collection-v1.json");
                File.WriteAllText(path, "{\"Version\":1,\"Owned\":[\"" + agitos[0] + "\"]}");
                var collection = new FarmCollection(root); var stale = new FarmCollection(root);
                Check(collection.LoadError == null && collection.IsOwned(agitos[0]) && !collection.IsPriority(frozen), "Legacy collection lost marks");
                int changes = 0; collection.Changed += _ => changes++;
                collection.SetPriority(frozen.ToLowerInvariant(), true); collection.SetPriority(frozen, true);
                Check(changes == 1 && !collection.IsOwned(frozen) && collection.IsPriority(frozen), "Priority is not independent or emitted twice");
                collection.SetPriority(agitos[0], true);
                Check(!collection.IsPriority(agitos[1]), "Same-name variants merged");
                var bytes = File.ReadAllBytes(path);
                Throws<InvalidOperationException>(() => stale.SetOwned(frozen, true));
                Check(!stale.IsOwned(frozen) && File.ReadAllBytes(path).SequenceEqual(bytes), "Stale owned write erased priorities");
                var reopened = new FarmCollection(root);
                Check(reopened.LoadError == null && reopened.IsOwned(agitos[0]) && reopened.IsPriority(agitos[0]) && reopened.IsPriority(frozen), "Restart lost marks");
                var rows = table.Matrix(1, "Ultimate", "Forest");
                var filtered = CollectionProgress.Filter(rows, reopened, CollectionFilter.Priority);
                var refs = filtered.SelectMany(r => r.Cells.SelectMany(c => c)).ToArray();
                Check(refs.Length >= 2 && refs.All(r => r.Item.Id == frozen) && filtered.All(r => r.Cells.Count == 10), "Pending filter wrong");
                var progress = CollectionProgress.CountPriorities(table.Rows, reopened);
                int expected = table.Rows.Any(r => r.Item.Id == agitos[0]) ? 2 : 1;
                Check(progress == new CollectionProgress(expected - 1, expected), "Priority progress counted duplicates");
                reopened.SetOwned(frozen, true);
                Check(reopened.IsPriority(frozen) && CollectionProgress.Filter(rows, reopened, CollectionFilter.Priority).Length == 0, "Completed goal still pending or lost its star");
                reopened.SetOwned(frozen, false);
                Check(CollectionProgress.Filter(rows, reopened, CollectionFilter.Priority).Length > 0, "Uncheck did not restore pending goal");
                bytes = File.ReadAllBytes(path);
                using (ProfileWriteLock.Acquire(saves, "collection.write.lock"))
                    Throws<IOException>(() => reopened.SetPriority(frozen, false));
                Check(reopened.IsPriority(frozen) && File.ReadAllBytes(path).SequenceEqual(bytes), "Failed priority write changed state");
                reopened.SetPriority(frozen, false); reopened.SetPriority(agitos[0], false);
                var final = new FarmCollection(root);
                Check(final.LoadError == null && final.IsOwned(agitos[0]) && !final.IsPriority(frozen) && !final.IsPriority(agitos[0]), "Removing objectives affected ownership");
                using (var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path)))
                    Check(doc.RootElement.GetProperty("Version").GetInt32() == 1, "Empty objectives should use legacy format");
                foreach (var invalid in new[] { "{\"Version\":2,\"Owned\":[],\"Priorities\":null}", "{\"Version\":2,\"Owned\":[],\"Priorities\":[\"0200\",\"020000\"]}" })
                {
                    File.WriteAllText(path, invalid); var corrupt = new FarmCollection(root);
                    Check(corrupt.LoadError != null, "Invalid priorities accepted");
                    Throws<InvalidOperationException>(() => corrupt.SetPriority(frozen, true));
                    Check(File.ReadAllText(path) == invalid, "Corrupt priorities overwritten");
                }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
        Run("Farm objectives: WPF synchronized stars and read-only table isolation", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var collection = new FarmCollection();
                    var workspace = new DropTableWorkspace(table, collection);
                    var tabs = (TabControl)workspace.Content;
                    var plain = (DropMatrixView)((TabItem)tabs.Items[0]).Content;
                    var detail = new DropTableView(table); // Exercise the retained read-only view independently.
                    var view = (DropMatrixView)((TabItem)tabs.Items[1]).Content;
                    static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
                    {
                        if (node is T match) yield return match;
                        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                            foreach (var found in Find<T>(child)) yield return found;
                    }
                    var row = table.Matrix(1, "Ultimate", "Forest").First(r => r.Cells.Count(c => c.Any(x => x.Item.Id == frozen)) >= 2);
                    var stars = view.BuildVisual(row).Cells.SelectMany(c => Find<Button>(c)).Where(c => AutomationProperties.GetName(c).EndsWith("(" + frozen + ")", StringComparison.Ordinal)).ToArray();
                    Check(stars.Length >= 2 && stars.All(s => (string)s.Content == "☆"), "Initial stars missing");
                    stars[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(collection.IsPriority(frozen) && stars.All(s => (string)s.Content == "★"), "Priority click did not synchronize");
                    collection.SetOwned(frozen, true);
                    Check(stars.All(s => (string)s.Content == "★"), "Ownership removed stars");
                    stars[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(!collection.IsPriority(frozen) && collection.IsOwned(frozen) && stars.All(s => (string)s.Content == "☆"), "Removing star affected owned mark");
                    Check(!plain.BuildVisual(row).Cells.SelectMany(c => Find<Button>(c)).Any() &&
                        !Find<Button>(detail).Any(b => b.Content is string t && (t == "☆" || t == "★")), "Read-only view got priority buttons");
                    collection.SetPriority(frozen, true); workspace.RefreshLanguage(); detail.RefreshLanguage();
                    var refreshed = view.BuildVisual(row).Cells.SelectMany(c => Find<Button>(c)).Where(c => AutomationProperties.GetName(c).EndsWith("(" + frozen + ")", StringComparison.Ordinal)).ToArray();
                    Check(refreshed.Length == stars.Length && refreshed.All(s => (string)s.Content == "★"), "Language refresh lost priority stars");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
