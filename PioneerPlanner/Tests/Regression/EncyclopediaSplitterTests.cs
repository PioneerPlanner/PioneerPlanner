using System;
using System.IO;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void EncyclopediaSplitterTests(string data)
    {
        Run("Encyclopedia layout: adjustable columns, bounded widths and compact previews", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
                    var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
                    var item = new ItemEncyclopediaView(items);
                    var enemy = new EnemyEncyclopediaView(enemies, items);
                    void Verify(FrameworkElement view, string first, string middle, string gap1, string gap2,
                        string splitter1, string splitter2, Action preview)
                    {
                        T Get<T>(string name) where T : class => (T)view.FindName(name);
                        var a = Get<ColumnDefinition>(first);
                        var b = Get<ColumnDefinition>(middle);
                        var c = Get<ColumnDefinition>("DetailColumn");
                        var g1 = Get<ColumnDefinition>(gap1);
                        var g2 = Get<ColumnDefinition>(gap2);
                        var s1 = Get<GridSplitter>(splitter1);
                        var s2 = Get<GridSplitter>(splitter2);
                        Check(a.Width.IsStar && b.Width.IsStar && c.Width.IsStar, "Columns must adapt to window size");
                        Check(a.MinWidth > 0 && b.MinWidth > 0 && c.MinWidth > 0, "Missing minimum width");
                        Check(g1.Width.Value == 10 && g2.Width.Value == 10, "Wrong splitter gutter");
                        Check(Grid.GetColumn(s1) == 1 && Grid.GetColumn(s2) == 3, "Wrong splitter placement");
                        foreach (var splitter in new[] { s1, s2 })
                        {
                            Check(splitter.ResizeDirection == GridResizeDirection.Columns &&
                                splitter.ResizeBehavior == GridResizeBehavior.PreviousAndNext &&
                                splitter.ShowsPreview, "Wrong splitter behavior");
                        }
                        bool isEnemy = view is EnemyEncyclopediaView;
                        var defaults = EncyclopediaColumnLayout.Capture(view, isEnemy);
                        Check(defaults != null, "Missing initial column weights");
                        Check(EncyclopediaColumnLayout.Restore(view, isEnemy, [2, 3, 5]), "Restore failed");
                        var saved = EncyclopediaColumnLayout.Capture(view, isEnemy)!;
                        Check(Math.Abs(saved[0] - 0.2) < 1e-10 && Math.Abs(saved[1] - 0.3) < 1e-10 &&
                            Math.Abs(saved[2] - 0.5) < 1e-10, "Restored weights differ");
                        Check(!EncyclopediaColumnLayout.Restore(view, isEnemy, [0, 3, 5]), "Invalid weights accepted");
                        Check(EncyclopediaColumnLayout.Capture(view, isEnemy)!.SequenceEqual(saved), "Invalid restore changed columns");
                        Check(EncyclopediaColumnLayout.Restore(view, isEnemy, defaults), "Default restore failed");
                        preview();
                        Check(EncyclopediaColumnLayout.Capture(view, isEnemy) == null &&
                            !EncyclopediaColumnLayout.Restore(view, isEnemy, saved), "Preview must never persist or restore columns");
                        Check(a.MinWidth == 0 && b.MinWidth == 0 && a.Width.Value == 0 && b.Width.Value == 0 &&
                            g1.Width.Value == 0 && g2.Width.Value == 0 && c.Width.IsStar, "Preview retained hidden columns");
                        Check(s1.Visibility == Visibility.Collapsed && s2.Visibility == Visibility.Collapsed,
                            "Preview retained splitters");
                    }
                    var primary = (UniformGrid)enemy.FindName("PrimaryStatsGrid");
                    var secondary = (UniformGrid)enemy.FindName("StatsGrid");
                    var search = (TextBox)enemy.FindName("SearchBox");
                    Check(primary.Columns == 2 && secondary.Columns == 3, "Wrong enemy stat layout");
                    search.Text = "Hildebear";
                    Check(primary.Children.Count == 2 && secondary.Children.Count == 7, "Missing enemy stat tiles");
                    string TileLabel(UIElement e) => ((TextBlock)((StackPanel)((Border)e).Child).Children[0]).Text;
                    Check(primary.Children.Cast<UIElement>().Select(TileLabel).SequenceEqual(new[] { "HP", "EXP" }) &&
                        secondary.Children.Cast<UIElement>().Select(TileLabel).SequenceEqual(EnemyCatalog.StatKeys.Skip(2)), "Wrong enemy stat identities");
                    search.Text = "no-match-for-stat-layout";
                    Check(primary.Children.Count == 0 && secondary.Children.Count == 0, "Stale enemy stat tiles");
                    search.Text = "Hildebear";
                    Check(primary.Children.Count == 2 && secondary.Children.Count == 7, "Enemy stat tiles did not refresh");
                    Verify(item, "CategoryColumn", "ResultColumn", "CategoryGap", "ResultGap", "CategorySplitter", "ResultSplitter", item.UsePreviewLayout);
                    Verify(enemy, "ContextColumn", "ListColumn", "ContextGap", "ListGap", "ContextSplitter", "ListSplitter", enemy.UsePreviewLayout);
                    const string key = "Encyclopedia.ResizeColumns";
                    Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing resize translation");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
