using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using PioneerPlanner.Views;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void DropTableTests(string data)
    {
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        var table = new DropTableCatalog(items, enemies);
        Run("Farm tables: all exact references, zone grouping and rates preserved", () =>
        {
            var expected = items.All.SelectMany(i => items.Drops.ForItem(i.Id)).ToHashSet();
            Check(table.Rows.Count == 5549 && expected.SetEquals(table.Rows.Select(r => r.Reference)), "Drop table loses or adds references");
            Check(table.Rows.All(r => r.Item.Id == r.Reference.ItemId), "Wrong item identity");
            Check(table.Rows.Count(r => r.Reference.CalculatedProbability.HasValue) == 3570, "Calculated coverage changed");
            Check(table.Rows.Count(r => r.Reference.IsAcquisitionUnconfirmed) == 30, "Warnings lost");
            Check(table.Rows.Count(r => !r.Reference.IsEnemySource) == 1949, "Box rows lost");
            Check(table.Rows.Where(r => !r.Reference.IsEnemySource).All(r => r.Zone != EnemyCatalog.OtherZone), "Box classification incomplete");
            Check(table.Rows.Where(r => r.Reference.SourceId == "BULCLAW" && r.Reference.Episode == 1).All(r => r.Zone == "Ruins"), "Enemy zone mismatch");
            Check(DropTableCatalog.BoxZone(2, "Box-VRTempleAlpha") == "Temple" && DropTableCatalog.BoxZone(2, "Box-Seaside") == "CentralControl", "Episode II box classification");
            Check(DropTableCatalog.BoxZone(2, "Box-Forest1") == EnemyCatalog.OtherZone && DropTableCatalog.BoxZone(1, "Box-Unknown") == EnemyCatalog.OtherZone, "Unknown box assigned an invented area");
            Check(!table.Zones(1).Contains("Temple") && !table.Zones(2).Contains("Forest"), "Area leaks between episodes");
        });
        Run("Farm tables: combined filters, bilingual names, stable paging and empty results", () =>
        {
            var evil = table.Filter(1, "Ultimate", "Ruins", "Pinkal", "  evil curst  ").Single();
            Check(evil.Reference.ItemId == "005100" && evil.Reference.SourceId == "BULCLAW" && evil.Reference.LocalDar == 45, "Evil Curst witness mismatch");
            Check(evil.Reference.CalculatedProbability.HasValue && evil.Reference.FormatDisplayRate(false) == "≈ 1/22405.47", "Table diverges from encyclopedia rate");
            Check(table.Filter(1, "Ultimate", "Forest", "Pinkal", "evil curst").Length == 0, "Zone ignored");
            Check(table.Filter(query: "005100").Any(r => r.Reference == evil.Reference), "Item code search failed");
            Check(table.Filter(query: evil.Item.FrenchName).Contains(evil), "French search failed");
            Check(table.Filter(1, "Ultimate", "Forest", query: "Hildeblue").Any(r => r.Reference.SourceId == "HILDEBLUE"), "Normal enemy alias not searchable in Ultimate");
            var full = table.Filter();
            var allPages = Enumerable.Range(0, DropTableCatalog.PageCount(full.Length)).SelectMany(p => DropTableCatalog.Page(full, p)).ToArray();
            Check(allPages.SequenceEqual(full), "Pages skip or duplicate rows");
            Check(DropTableCatalog.Page(full, -1).SequenceEqual(DropTableCatalog.Page(full, 0)), "Negative page not clamped");
            Check(DropTableCatalog.Page(full, int.MaxValue).SequenceEqual(DropTableCatalog.Page(full, DropTableCatalog.PageCount(full.Length) - 1)), "Overflow page not clamped");
            Check(DropTableCatalog.PageCount(0) == 1 && DropTableCatalog.Page(Array.Empty<DropTableRow>(), 5).Length == 0, "Empty page handling");
            foreach (var key in new[] { "Farm.Group", "Farm.Nav", "Farm.Title", "Farm.Zone", "Farm.Section", "Farm.Search", "Farm.Item", "Farm.Reset", "Farm.ZoneNote" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing translation: " + key);
        });
        Run("Farm matrix: ten canonical columns, all contexts and multi-drop cells preserved", () =>
        {
            var flattened = new System.Collections.Generic.List<DropTableRow>();
            foreach (int episode in new[] { 1, 2 })
            foreach (string difficulty in DropPresentation.Difficulties)
            foreach (string zone in table.Zones(episode))
            {
                var matrix = table.Matrix(episode, difficulty, zone);
                var actual = matrix.SelectMany(row => row.Cells.SelectMany(cell => cell)).ToArray();
                var expected = table.Filter(episode, difficulty, zone);
                Check(actual.Length == expected.Length && actual.ToHashSet().SetEquals(expected), "Matrix lost references in context");
                Check(matrix.Select(r => r.Source.SourceId).Distinct().Count() == matrix.Length, "Duplicate source row");
                foreach (var row in matrix)
                {
                    Check(row.Cells.Count == 10, "Incorrect matrix column count");
                    for (int i = 0; i < row.Cells.Count; i++)
                        Check(row.Cells[i].All(r => r.Reference.SectionId == GameConstants.Sections[i] &&
                            r.Reference.SourceId == row.Source.SourceId && r.Reference.Episode == episode &&
                            r.Reference.Difficulty == difficulty && r.Zone == zone), "Wrong matrix cell context");
                }
                flattened.AddRange(actual);
            }
            Check(flattened.Count == 5549 && flattened.ToHashSet().SetEquals(table.Rows), "Matrix total differs from catalogue");
            var ruins = table.Matrix(1, "Ultimate", "Ruins");
            var evil = ruins.Single(row => row.Source.SourceId == "BULCLAW").Cells[Array.IndexOf(GameConstants.Sections, "Pinkal")]
                .Single(r => r.Reference.ItemId == "005100");
            Check(evil.Reference.LocalDar == 45 && evil.Reference.FormatDisplayRate(false) == "≈ 1/22405.47", "Matrix rate changed");
            Check(table.Matrix(1, "Ultimate", "Forest").Any(row => row.Source.SourceId == "HILDEBLUE" && row.Rare), "Rare enemy marker lost");
            Check(table.Rows.Where(r => !r.Reference.IsEnemySource).GroupBy(r => (r.Reference.Episode, r.Reference.Difficulty, r.Reference.SourceId, r.Reference.SectionId)).Any(g => g.Count() > 1), "Expected multiple box drops");
            Check(table.Matrix(2, "Ultimate", "Forest").Length == 0 && table.Matrix(1, "invalid", "Forest").Length == 0, "Invalid matrix context accepted");
            foreach (var key in new[] { "Farm.Matrix", "Farm.Detailed", "Farm.MatrixCount", "Farm.MatrixHint", "Farm.Unconfirmed", "Farm.MatrixEnemies", "Farm.MatrixBoxes", "Farm.RateNote" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing matrix translation: " + key);
        });
        Run("Farm matrix: WPF tabs, exact links and fixed source column", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var workspace = new DropTableWorkspace(table);
                    var tabs = (TabControl)workspace.Content;
                    Check(tabs.Items.Count == 2 && tabs.SelectedIndex == 0, "Only matrix and collection should be visible; matrix opens first");
                    var matrix = (DropMatrixView)((TabItem)tabs.Items[0]).Content;
                    var collection = (DropMatrixView)((TabItem)tabs.Items[1]).Content;
                    var detail = new DropTableView(table); // Retained internal view, not a navigation tab.
                    Check(Equals(((TabItem)tabs.Items[0]).Header, Loc.T("Farm.Matrix")) &&
                        Equals(((TabItem)tabs.Items[1]).Header, Loc.T("Farm.Collection")), "Unexpected farm tab headers");
                    var grid = ((Grid)matrix.Content).Children.OfType<DataGrid>().Single();
                    Check(grid.Columns.Count == 11 && grid.FrozenColumnCount == 1 && grid.HeadersVisibility == DataGridHeadersVisibility.Column,
                        "Matrix columns or frozen header configuration");
                    for (int i = 0; i < GameConstants.Sections.Length; i++)
                    {
                        var badge = (StackPanel)grid.Columns[i + 1].Header;
                        Check(badge.Children.OfType<SectionIdIcon>().Single().SectionId == GameConstants.Sections[i], "Incorrect header ID");
                    }
                    DropReference? openedItem = null, openedEnemy = null;
                    workspace.ItemRequested += r => openedItem = r;
                    workspace.EnemyRequested += r => openedEnemy = r;
                    var row = table.Matrix(1, "Ultimate", "Ruins").Single(r => r.Source.SourceId == "BULCLAW");
                    var visual = matrix.BuildVisual(row);
                    var sourceLink = ((TextBlock)((Border)visual.Cells[0]).Child).Inlines.OfType<Hyperlink>().Single();
                    sourceLink.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                    Check(openedEnemy == row.Source, "Monster link lost its reference context");
                    int pinkal = Array.IndexOf(GameConstants.Sections, "Pinkal");
                    var entries = (StackPanel)((Border)visual.Cells[pinkal + 1]).Child;
                    var itemLink = entries.Children.OfType<TextBlock>().SelectMany(t => t.Inlines.OfType<Hyperlink>()).Single();
                    itemLink.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
                    Check(openedItem == row.Cells[pinkal].Single().Reference, "Item link lost exact code or context");
                    var box = table.Matrix(1, "Ultimate", "Forest").First(r => !r.Source.IsEnemySource);
                    var boxVisual = matrix.BuildVisual(box);
                    Check(!((TextBlock)((Border)boxVisual.Cells[0]).Child).Inlines.OfType<Hyperlink>().Any(), "Box source opens a monster preview");
                    // Section headers are visual-only and remain aligned with all eleven columns.
                    var models = table.Matrix(1, "Ultimate", "Mines");
                    var grouped = matrix.BuildRows(models);
                    int enemyCount = models.Count(r => r.Source.IsEnemySource);
                    int boxCount = models.Length - enemyCount;
                    Check(enemyCount > 0 && boxCount > 0 && grouped.Length == models.Length + 2, "Expected two section headers");
                    Check(grouped[0].Model == null && grouped[enemyCount + 1].Model == null, "Missing section separator");
                    Check(grouped.Where(r => r.Model != null).Select(r => r.Model).SequenceEqual(models), "Section headers changed source rows");
                    Check(grouped.All(r => r.Cells.Length == 11), "Section column alignment changed");
                    Check(((TextBlock)((Border)grouped[0].Cells[0]).Child).Text == Loc.F("Farm.MatrixEnemies", enemyCount), "Incorrect enemy heading");
                    Check(((TextBlock)((Border)grouped[enemyCount + 1].Cells[0]).Child).Text == Loc.F("Farm.MatrixBoxes", boxCount), "Incorrect box heading");
                    Check(matrix.BuildRows(Array.Empty<DropMatrixRow>()).Length == 0, "Empty chart has synthetic rows");
                    var boxesOnly = matrix.BuildRows(models.Where(r => !r.Source.IsEnemySource).ToArray());
                    Check(boxesOnly.Length == boxCount + 1 && boxesOnly[0].Model == null && boxesOnly.Skip(1).All(r => r.Model != null && !r.Model.Source.IsEnemySource), "Empty enemy section rendered");
                    Check(((TextBlock)((Border)boxVisual.Cells[0]).Child).VerticalAlignment == VerticalAlignment.Top, "Box label not aligned to top");
                    Check(((StackPanel)((Border)boxVisual.Cells[1]).Child).VerticalAlignment == VerticalAlignment.Top, "Box contents not aligned to top");
                    // Farm rows must not obscure neighbouring cells with hover information.
                    static bool HasTooltip(DependencyObject node)
                    {
                        if (ToolTipService.GetToolTip(node) != null) return true;
                        return LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>().Any(HasTooltip);
                    }
                    Check(grouped.SelectMany(r => r.Cells).All(c => !HasTooltip(c)), "Matrix tooltip remains");
                    Check(visual.Cells.All(c => !HasTooltip(c)) && boxVisual.Cells.All(c => !HasTooltip(c)), "Item or box tooltip remains");
                    Check(!HasTooltip(detail), "Detailed farm search tooltip remains");
                    Check(!Loc.T("Farm.RateNote", true).Contains("Survoler") && !Loc.T("Farm.RateNote", false).Contains("Hover"), "Farm note advertises removed tooltips");
                    tabs.SelectedIndex = 1; tabs.SelectedIndex = 0;
                    Check(ReferenceEquals(((TabItem)tabs.Items[0]).Content, matrix) && ReferenceEquals(((TabItem)tabs.Items[1]).Content, collection), "Switching tabs recreates view state");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
