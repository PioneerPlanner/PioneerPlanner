using System;
using System.IO;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void WindowPlacementPreferencesTests()
    {
        Run("Window preferences: local round-trip, maximized state and invalid input", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-window-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new WindowPlacementPreferences(root);
                var columns = new EncyclopediaLayoutPreferences(root);
                var original = new SavedWindowPlacement(-1700, 100, 1280, 800, true);
                Check(store.Load() == null, "Missing placement must use defaults");
                Check(columns.Save(false, [2, 3, 5]), "Could not save column preference");
                Check(store.Save(original) && new WindowPlacementPreferences(root).Load() == original, "Window round-trip failed");
                Check(!store.Save(null) && !store.Save(original with { Width = 0 }) && store.Load() == original, "Invalid save replaced valid placement");
                string path = Path.Combine(root, "Layout", "main-window-v1.json");
                foreach (string invalid in new[] { "not json", "null", "{}", "{\"X\":0,\"Y\":0,\"Width\":-1,\"Height\":800}", new string(' ', 4097) })
                {
                    File.WriteAllText(path, invalid);
                    Check(store.Load() == null, "Invalid placement accepted");
                    Check(columns.Load(false) != null, "Window preferences affected columns");
                }
                Check(store.Save(original with { Maximized = false }) && store.Load()?.Maximized == false, "Normal state lost");
                Check(Directory.GetFiles(Path.Combine(root, "Layout")).Length == 2, "Temporary files remain");
                string blocked = Path.Combine(root, "blocked");
                File.WriteAllText(blocked, "not a directory");
                var unavailable = new WindowPlacementPreferences(blocked);
                Check(!unavailable.Save(original) && unavailable.Load() == null, "Unavailable path not handled");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
        Run("Window preferences: visible bounds, disconnected monitor and smaller work area", () =>
        {
            var original = new SavedWindowPlacement(-1700, 100, 1280, 800, true);
            Check(original.Fit(-1920, 0, 0, 1040) == original, "Valid secondary monitor placement changed");
            Check(original.Fit(0, 40, 1920, 1080) == (original with { X = 0 }), "Disconnected monitor not recovered");
            var small = original.Fit(10, 40, 810, 640);
            Check(small == new SavedWindowPlacement(10, 40, 800, 600, true), "Small work area not respected");
            var corner = new SavedWindowPlacement(1800, 1000, 1000, 600, false);
            Check(corner.Fit(0, 0, 1920, 1040) == new SavedWindowPlacement(920, 440, 1000, 600, false), "Partly offscreen window not moved");
            Check(corner.Fit(0, 0, 0, 0) == corner, "Invalid work area changed placement");
        });
    }
}
