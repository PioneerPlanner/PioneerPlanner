using System;
using System.IO;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void InterfacePreferencesResetTests()
    {
        Run("Interface reset: six preferences only, missing files, failure and retry", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-interface-reset-" + Guid.NewGuid().ToString("N"));
            try
            {
                var columns = new EncyclopediaLayoutPreferences(root);
                var window = new WindowPlacementPreferences(root);
                var display = new DisplayPreferences(root);
                bool Reset() => columns.Reset() & window.Reset() & display.Reset();
                Check(Reset(), "Absent preferences must reset successfully");
                Check(columns.Save(false, [2,3,5]) && columns.Save(true, [3,3,4]) &&
                    window.Save(new SavedWindowPlacement(10,20,1280,800,true)) &&
                    display.SaveItems(new ItemDisplaySettings(1, ItemSection.Shield, WeaponSort.MaxAtp,
                        DefenseSort.Level, DefenseSort.MaxEvp, UnitSort.ATA, true,false,true,false)) &&
                    display.SaveEnemies(new EnemyDisplaySettings(1,2,"Ultimate","Online")) &&
                    display.SaveMags(new MagDisplaySettings(1,2)), "Could not seed preferences");
                string[] protectedFiles = ["characters.json", "language.txt", "saved.mag", "target.build",
                    Path.Combine("Layout","future-preference.json")];
                foreach (string file in protectedFiles) File.WriteAllText(Path.Combine(root,file), file);
                Check(Reset(), "Reset failed");
                Check(columns.Load(false)==null && columns.Load(true)==null && window.Load()==null &&
                    display.LoadItems()==null && display.LoadEnemies()==null && display.LoadMags()==null, "Preference survived reset");
                foreach (string file in protectedFiles)
                    Check(File.ReadAllText(Path.Combine(root,file))==file, "Unrelated file changed: " + file);
                Check(Directory.GetFiles(Path.Combine(root,"Layout")).Length==1 && Reset(), "Reset not idempotent");
                // A directory at an expected file path must not be deleted recursively.
                string blocked = Path.Combine(root,"Layout","items-columns-v1.json");
                Directory.CreateDirectory(blocked);
                File.WriteAllText(Path.Combine(blocked,"keep.txt"),"keep");
                Check(display.SaveMags(new MagDisplaySettings(1,1)), "Could not seed retry");
                Check(!Reset() && File.Exists(Path.Combine(blocked,"keep.txt")) && display.LoadMags()==null,
                    "Failure not reported, directory removed, or later files skipped");
                Directory.Delete(blocked,true);
                Check(Reset() && display.SaveMags(new MagDisplaySettings(1,1)), "Retry or later save failed");
                foreach (string suffix in new[] {"Title","Hint","Button","Confirm","Success","Error"})
                {
                    string key="InterfaceReset."+suffix;
                    Check(Loc.T(key,true)!=key && Loc.T(key,false)!=key && Loc.T(key,true)!=Loc.T(key,false), key);
                }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
        });
        Run("Interface audit: backup isolation and fresh preference session after reset", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-interface-audit-" + Guid.NewGuid().ToString("N"));
            try
            {
                string saves = Path.Combine(root, "Saves");
                Directory.CreateDirectory(saves);
                var character = new PioneerPlanner.Models.Character
                {
                    Name = "Interface audit", ClassName = "RAmar", SectionId = "Yellowboze", Level = 124,
                    MagPow = 120, PowerMaterials = 87, TargetBuild = "opaque-target"
                };
                string roster = Path.Combine(saves, "characters.json");
                File.WriteAllText(roster, System.Text.Json.JsonSerializer.Serialize(new[] { character }));
                string language = Path.Combine(root, "language.txt");
                File.WriteAllText(language, "fr");
                var snapshot = LocalBackupService.Capture(root, "fr");
                string backup = Path.Combine(root, "audit.ppbackup");
                LocalBackupService.Write(backup, snapshot);
                string originalBackup = File.ReadAllText(backup);
                var columns = new EncyclopediaLayoutPreferences(root);
                var window = new WindowPlacementPreferences(root);
                var display = new DisplayPreferences(root);
                var placement = new SavedWindowPlacement(-1700, 100, 1280, 800, true);
                var items = new ItemDisplaySettings(1, ItemSection.Shield, WeaponSort.MaxAtp,
                    DefenseSort.Level, DefenseSort.MaxEvp, UnitSort.ATA, true, false, true, false);
                var enemies = new EnemyDisplaySettings(1, 2, "Ultimate", "Online");
                var mags = new MagDisplaySettings(1, 2);
                bool SaveAll() => columns.Save(false, [2,3,5]) && columns.Save(true, [3,3,4]) &&
                    window.Save(placement) && display.SaveItems(items) && display.SaveEnemies(enemies) && display.SaveMags(mags);
                bool Reset() => columns.Reset() & window.Reset() & display.Reset();
                Check(SaveAll(), "Initial preferences not saved");
                string layout = Path.Combine(root, "Layout");
                Check(Directory.GetFiles(layout).Length == 6, "Unexpected preference file count");
                File.WriteAllText(Path.Combine(layout, "enemies-display-v1.json"), "not json");
                Check(Reset(), "Reset of mixed valid and malformed preferences failed");
                Check(Directory.GetFiles(layout).Length == 0, "Preference files remain after reset");
                // Fresh store instances emulate the persistence layer of a new launch.
                columns = new EncyclopediaLayoutPreferences(root);
                window = new WindowPlacementPreferences(root);
                display = new DisplayPreferences(root);
                Check(columns.Load(false) == null && columns.Load(true) == null && window.Load() == null &&
                    display.LoadItems() == null && display.LoadEnemies() == null && display.LoadMags() == null,
                    "Fresh session did not start at defaults");
                Check(SaveAll(), "Fresh session cannot save preferences");
                columns = new EncyclopediaLayoutPreferences(root);
                window = new WindowPlacementPreferences(root);
                display = new DisplayPreferences(root);
                Check(columns.Load(false) is { Length: 3 } itemWidths && Math.Abs(itemWidths[0] - 0.2) < 1e-10 &&
                    columns.Load(true) is { Length: 3 } enemyWidths && Math.Abs(enemyWidths[0] - 0.3) < 1e-10 &&
                    window.Load() == placement && display.LoadItems() == items && display.LoadEnemies() == enemies &&
                    display.LoadMags() == mags && Directory.GetFiles(layout).Length == 6, "Fresh preferences did not round-trip");
                Check(LocalBackupService.Capture(root, "fr") == snapshot && LocalBackupService.Read(backup) == snapshot &&
                    File.ReadAllText(backup) == originalBackup && File.ReadAllText(language) == "fr", "Saved character or backup changed");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
    }
}
