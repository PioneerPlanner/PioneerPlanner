using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void DisplayPreferencesTests(string data)
    {
        var itemSettings = new ItemDisplaySettings(1, ItemSection.Shield, WeaponSort.MaxAtp,
            DefenseSort.Level, DefenseSort.MaxEvp, UnitSort.ATA, true, false, true, false);
        var enemySettings = new EnemyDisplaySettings(1, 2, "Ultimate", "Online");
        var magSettings = new MagDisplaySettings(1, 2);
        Run("Display preferences: independent files, round-trip and invalid settings", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-display-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new DisplayPreferences(root);
                Check(store.LoadItems() == null && store.LoadEnemies() == null && store.LoadMags() == null, "Missing settings must use defaults");
                Check(store.SaveItems(itemSettings) && store.SaveEnemies(enemySettings) && store.SaveMags(magSettings), "Save failed");
                var reopened = new DisplayPreferences(root);
                Check(reopened.LoadItems() == itemSettings && reopened.LoadEnemies() == enemySettings && reopened.LoadMags() == magSettings, "Round-trip failed");
                Check(!store.SaveItems(itemSettings with { Section = (ItemSection)99 }) &&
                    !store.SaveItems(itemSettings with { UnitOrder = (UnitSort)99 }) &&
                    !store.SaveEnemies(enemySettings with { Episode = 3 }) &&
                    !store.SaveEnemies(enemySettings with { Difficulty = "unknown" }) &&
                    !store.SaveMags(magSettings with { Grouping = -1 }), "Invalid preference accepted");
                Check(reopened.LoadItems() == itemSettings && reopened.LoadEnemies() == enemySettings && reopened.LoadMags() == magSettings, "Invalid save replaced valid preference");
                string path = Path.Combine(root, "Layout", "enemies-display-v1.json");
                foreach (string invalid in new[] { "not json", "null", "{}", "{\"Version\":1,\"Episode\":2}", new string(' ', 4097) })
                {
                    File.WriteAllText(path, invalid);
                    Check(reopened.LoadEnemies() == null && reopened.LoadItems() == itemSettings && reopened.LoadMags() == magSettings, "Corruption affected another view");
                }
                Check(store.SaveEnemies(enemySettings) && Directory.GetFiles(Path.Combine(root, "Layout")).Length == 3, "Recovery failed or temporary files remain");
                var blocked = Path.Combine(root, "blocked"); File.WriteAllText(blocked, "file");
                var unavailable = new DisplayPreferences(blocked);
                Check(!unavailable.SaveMags(magSettings) && unavailable.LoadMags() == null, "Unavailable directory not handled");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
        Run("Display preferences: WPF restored browsing settings and isolated previews", () =>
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
                    item.RestoreDisplay(itemSettings);
                    enemy.RestoreDisplay(enemySettings);
                    Check(item.CaptureDisplay() == itemSettings && enemy.CaptureDisplay() == enemySettings, "Settings not reflected by controls");
                    Check(((ComboBox)item.FindName("DefenseOrder")).SelectedValue is DefenseSort.MaxEvp &&
                        ((FrameworkElement)item.FindName("DefensePanel")).Visibility == Visibility.Visible, "Shield order or filter panel not restored");
                    Check(((TextBox)item.FindName("Query")).Text.Length == 0 && ((TextBox)enemy.FindName("SearchBox")).Text.Length == 0, "Search should not be persisted");
                    var previewItem = new ItemEncyclopediaView(items); previewItem.UsePreviewLayout(); previewItem.RestoreDisplay(itemSettings);
                    var previewEnemy = new EnemyEncyclopediaView(enemies, items); previewEnemy.UsePreviewLayout(); previewEnemy.RestoreDisplay(enemySettings);
                    Check(previewItem.CaptureDisplay() == null && previewEnemy.CaptureDisplay() == null, "Preview settings must not be persisted");
                    Check(item.CaptureDisplay() == itemSettings && enemy.CaptureDisplay() == enemySettings, "Preview affected main views");
                    var mags = new MagWorkspace(new ToolSession());
                    Check(mags.CaptureDisplay().Grouping == 0, "Default MAG grouping changed");
                    mags.RestoreDisplay(magSettings);
                    Check(mags.CaptureDisplay() == magSettings, "MAG grouping not restored");
                    mags.RestoreDisplay(magSettings with { Grouping = 99 });
                    Check(mags.CaptureDisplay() == magSettings, "Invalid MAG grouping changed view");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
