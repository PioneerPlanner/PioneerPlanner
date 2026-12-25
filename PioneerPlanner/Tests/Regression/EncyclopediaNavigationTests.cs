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
    private static void EncyclopediaNavigationTests(string data)
    {
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        Run("Encyclopedia links: exact identity, enemy context and reciprocal references", () =>
        {
            int monsterRows = 0, boxRows = 0;
            foreach (var r in items.All.SelectMany(i => items.Drops.ForItem(i.Id)))
            {
                Check(items.Find(r.ItemId)?.Id == r.ItemId, "Unknown item target");
                if (!r.IsEnemySource) { boxRows++; continue; }
                var target = enemies.Definitions.Single(e => e.Id == r.SourceId);
                Check(target.Episodes.Contains(r.Episode) && target.DisplayName(r.Difficulty) == r.EnemyName, "Enemy target mismatch");
                Check(items.Drops.ForEnemy(target.Id, r.Episode, r.Difficulty).Contains(r), "Missing reciprocal reference");
                monsterRows++;
            }
            Check(monsterRows == 3600 && boxRows == 1949, "Link coverage changed");
            foreach (var key in new[] { "Drops.OpenEnemy", "Drops.OpenItem", "Drops.LinkUnavailable", "Drops.PreviewTitle", "Drops.PreviewBack" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing link translation");
        });
        Run("Encyclopedia links: WPF selection, context filters and safe missing targets", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var itemView = new ItemEncyclopediaView(items);
                    var enemyView = new EnemyEncyclopediaView(enemies, items);
                    var reference = items.Drops.ForItem("004500").Single(r => r.SectionId == "Greennill");
                    T Get<T>(FrameworkElement view, string name) where T : class => (T)view.FindName(name);
                    var itemQuery = Get<TextBox>(itemView, "Query");
                    itemQuery.Text = "no-match-for-link";
                    var enemyQuery = Get<TextBox>(enemyView, "SearchBox");
                    enemyQuery.Text = "no-match-for-link";
                    Get<ComboBox>(enemyView, "ModeFilter").SelectedIndex = 1;
                    Check(enemyView.NavigateToEnemy(reference), "Cannot open enemy");
                    Check(Get<ComboBox>(enemyView, "EpisodeFilter").SelectedIndex == 0 && Get<ComboBox>(enemyView, "DifficultyFilter").SelectedIndex == 3, "Wrong enemy context");
                    Check(Get<ComboBox>(enemyView, "ModeFilter").SelectedIndex == 1, "Mode unexpectedly changed");
                    Check(Get<TextBlock>(enemyView, "DetailTitle").Text == "Hildetorr" && enemyQuery.Text == "", "Wrong enemy selected");
                    Check((string)Get<ComboBox>(enemyView, "EnemyDropSection").SelectedItem == reference.SectionId, "Wrong enemy Section ID");
                    DropReference? clicked = null;
                    enemyView.ItemRequested += r => clicked = r;
                    var links = Get<StackPanel>(enemyView, "EnemyDropRows").Children.OfType<Border>()
                        .Select(b => (Grid)b.Child).SelectMany(g => g.Children.OfType<TextBlock>())
                        .SelectMany(t => t.Inlines.OfType<Hyperlink>()).ToArray();
                    var frozen = links.Single(l => (l.ToolTip as string)?.EndsWith("004500", StringComparison.Ordinal) == true);
                    frozen.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, frozen));
                    Check(clicked == reference, "Wrong linked item");
                    Check(itemView.NavigateToItem(clicked!), "Cannot open item");
                    Check((Get<ListBox>(itemView, "Results").SelectedItem as ItemRow)?.Id == "004500", "Wrong item selected");
                    Check(Get<ComboBox>(itemView, "DropEpisodeFilter").SelectedIndex == 0 &&
                        Get<ComboBox>(itemView, "DropDifficultyFilter").SelectedIndex == 0 &&
                        Get<ComboBox>(itemView, "DropSectionFilter").SelectedIndex == 0 &&
                        Get<TextBox>(itemView, "DropQuery").Text == string.Empty, "Item inherited source filters");
                    Check(Get<ItemsControl>(itemView, "DropRows").ItemsSource.Cast<DropReferenceGroup>()
                        .SelectMany(g => g.Rows).SequenceEqual(DropPresentation.Filter(items.Drops.ForItem("004500"))),
                        "Item did not show all four Frozen Shooter sources");
                    Check(!enemyView.NavigateToEnemy(reference with { SourceId = "Box-Forest1" }) &&
                        !enemyView.NavigateToEnemy(reference with { SourceId = "UNKNOWN" }) &&
                        !enemyView.NavigateToEnemy(reference with { Difficulty = "UNKNOWN" }), "Invalid enemy target accepted");
                    Check(!itemView.NavigateToItem(reference with { ItemId = "UNKNOWN" }) && itemQuery.Text == "004500", "Invalid item target changed selection");
                    Check(Get<TextBlock>(enemyView, "DetailTitle").Text == "Hildetorr", "Invalid link changed enemy");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
        Run("Encyclopedia preview: independent detail, reusable window and unchanged source state", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                EncyclopediaPreviewWindow? preview = null;
                try
                {
                    var reference = items.Drops.ForItem("004500").Single(r => r.SectionId == "Greennill");
                    var sourceItem = new ItemEncyclopediaView(items);
                    var sourceEnemy = new EnemyEncyclopediaView(enemies, items);
                    T Get<T>(FrameworkElement view, string name) where T : class => (T)view.FindName(name);
                    Check(sourceItem.NavigateToItem(reference), "Cannot prepare source item");
                    var query = Get<TextBox>(sourceItem, "Query");
                    var selected = Get<ListBox>(sourceItem, "Results").SelectedItem;
                    var filter = Get<ComboBox>(sourceItem, "DropSectionFilter");
                    filter.SelectedValue = "Greennill"; // Explicit user filter, not an inherited one.
                    var dropPanel = Get<Expander>(sourceItem, "DropPanel");
                    dropPanel.IsExpanded = true;
                    var page = Get<TextBlock>(sourceItem, "DropPageLabel").Text;
                    var sourceSearch = Get<TextBox>(sourceEnemy, "SearchBox");
                    sourceSearch.Text = "no-match-for-preview";
                    Get<ComboBox>(sourceEnemy, "ModeFilter").SelectedIndex = 1;
                    preview = new EncyclopediaPreviewWindow(items, enemies);
                    Check(preview.TryPresent(reference, true, sourceEnemy.CurrentModeIndex), "Cannot present enemy");
                    var enemy = (preview.CurrentView as EnemyEncyclopediaView ?? throw new InvalidOperationException("Expected EnemyEncyclopediaView in preview"));
                    Check(!ReferenceEquals(enemy, sourceEnemy) && enemy.PreviewTitle == "Hildetorr", "Wrong preview instance or enemy");
                    Check(Get<Border>(enemy, "ContextCard").Visibility == Visibility.Collapsed &&
                        Get<Border>(enemy, "ListCard").Visibility == Visibility.Collapsed &&
                        Get<ColumnDefinition>(enemy, "ListColumn").MinWidth == 0, "Enemy preview layout is not compact");
                    Check(enemy.CurrentModeIndex == 1 && Get<ComboBox>(enemy, "DifficultyFilter").SelectedIndex == 3 &&
                        (string)Get<ComboBox>(enemy, "EnemyDropSection").SelectedItem == reference.SectionId,
                        "Enemy preview lost context");
                    var link = Get<StackPanel>(enemy, "EnemyDropRows").Children.OfType<Border>()
                        .Select(b => (Grid)b.Child).SelectMany(g => g.Children.OfType<TextBlock>())
                        .SelectMany(t => t.Inlines.OfType<Hyperlink>())
                        .Single(l => (l.ToolTip as string)?.EndsWith("004500", StringComparison.Ordinal) == true);
                    link.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, link));
                    var item = (preview.CurrentView as ItemEncyclopediaView ?? throw new InvalidOperationException("Expected ItemEncyclopediaView in preview"));
                    Check(!ReferenceEquals(item, sourceItem) && (Get<ListBox>(item, "Results").SelectedItem as ItemRow)?.Id == "004500", "Linked item not presented in same window");
                    Check(Get<Border>(item, "CategoryCard").Visibility == Visibility.Collapsed &&
                        Get<Border>(item, "ResultCard").Visibility == Visibility.Collapsed &&
                        Get<ComboBox>(item, "DropSectionFilter").SelectedIndex == 0 &&
                        Get<ComboBox>(item, "DropEpisodeFilter").SelectedIndex == 0 &&
                        Get<ComboBox>(item, "DropDifficultyFilter").SelectedIndex == 0 &&
                        Get<Expander>(item, "DropPanel").IsExpanded, "Item preview layout or unfiltered context changed");
                    Check(Get<ItemsControl>(item, "DropRows").ItemsSource.Cast<DropReferenceGroup>()
                        .SelectMany(g => g.Rows).SequenceEqual(DropPresentation.Filter(items.Drops.ForItem("004500"))),
                        "Item preview did not show every Frozen Shooter reference");
                    Check(!preview.TryPresent(reference with { SourceId = "Box-Forest1" }, true, 0) &&
                        !preview.TryPresent(reference with { ItemId = "UNKNOWN" }, false, 0) &&
                        ReferenceEquals(preview.CurrentView, item), "Invalid reference replaced preview");
                    Check(preview.BackButton.IsEnabled && preview.GoBack() && ReferenceEquals(preview.CurrentView, enemy), "Back lost the original monster view");
                    Check(enemy.CurrentModeIndex == 1 && Get<ComboBox>(enemy, "DifficultyFilter").SelectedIndex == 3 &&
                        (string)Get<ComboBox>(enemy, "EnemyDropSection").SelectedItem == reference.SectionId, "Back lost enemy context");
                    Check(!preview.GoBack(), "Back remained available at original monster");
                    // Follow again and verify a new external request clears the old chain.
                    link.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, link));
                    Check(preview.BackButton.IsEnabled, "Following a drop did not create history");
                    // Heaven Punisher spans both episodes and all ten Section IDs.
                    var heavenRows = items.Drops.ForItem("001E00");
                    Check(heavenRows.Count == 10 && heavenRows.Single(r => r.SectionId == "Purplenum").SourceId == "MERICAROL" &&
                        heavenRows.Select(r => r.SectionId).Distinct().Count() == 10 &&
                        heavenRows.Select(r => r.Episode).Distinct().Count() == 2, "Heaven Punisher baseline changed");
                    var heavenReference = heavenRows.Single(r => r.SectionId == "Bluefull");
                    Check(preview.TryPresent(heavenReference, false, 0), "Cannot present Heaven Punisher");
                    var heaven = (preview.CurrentView as ItemEncyclopediaView ?? throw new InvalidOperationException("Expected ItemEncyclopediaView in preview"));
                    Check(!preview.BackButton.IsEnabled && !preview.GoBack(), "External root reused old history");
                    Check(Get<ComboBox>(heaven, "DropEpisodeFilter").SelectedIndex == 0 &&
                        Get<ComboBox>(heaven, "DropDifficultyFilter").SelectedIndex == 0 &&
                        Get<ComboBox>(heaven, "DropSectionFilter").SelectedIndex == 0 &&
                        Get<TextBox>(heaven, "DropQuery").Text == string.Empty &&
                        Get<ItemsControl>(heaven, "DropRows").ItemsSource.Cast<DropReferenceGroup>()
                            .SelectMany(g => g.Rows).SequenceEqual(DropPresentation.Filter(heavenRows)),
                        "Heaven Punisher preview must show all ten player references");
                    Get<ComboBox>(heaven, "DropSectionFilter").SelectedValue = "Bluefull";
                    Check(Get<ItemsControl>(heaven, "DropRows").ItemsSource.Cast<DropReferenceGroup>()
                        .SelectMany(g => g.Rows).SequenceEqual(new[] { heavenReference }), "Manual preview filter stopped working");
                    Check(preview.TryPresent(heavenReference, false, 0) &&
                        Get<ItemsControl>((preview.CurrentView as ItemEncyclopediaView ?? throw new InvalidOperationException("Expected ItemEncyclopediaView in preview")), "DropRows").ItemsSource.Cast<DropReferenceGroup>()
                            .SelectMany(g => g.Rows).SequenceEqual(DropPresentation.Filter(heavenRows)),
                        "Reused preview inherited old filters");
                    Check(query.Text == "004500" && ReferenceEquals(Get<ListBox>(sourceItem, "Results").SelectedItem, selected) &&
                        (string)filter.SelectedValue == "Greennill" && dropPanel.IsExpanded && Get<TextBlock>(sourceItem, "DropPageLabel").Text == page,
                        "Source item state changed");
                    Check(sourceSearch.Text == "no-match-for-preview" && sourceEnemy.CurrentModeIndex == 1 &&
                        Get<Border>(sourceEnemy, "ContextCard").Visibility == Visibility.Visible, "Source enemy state changed");
                }
                catch (Exception ex) { failure = ex; }
                finally { preview?.Close(); }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
