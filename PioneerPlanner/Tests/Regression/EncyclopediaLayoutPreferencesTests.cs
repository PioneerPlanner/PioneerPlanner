using System;
using System.IO;
using System.Linq;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void EncyclopediaLayoutPreferencesTests()
    {
        Run("Encyclopedia preferences: separate local layouts, reopen and safe invalid input", () =>
        {
            var root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-layout-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new EncyclopediaLayoutPreferences(root);
                Check(store.Load(false) == null && store.Load(true) == null, "Missing preferences should use defaults");
                Check(store.Save(false, [2, 3, 5]) && store.Save(true, [1, 2, 1]), "Save failed");
                var reopened = new EncyclopediaLayoutPreferences(root);
                bool Equal(double[]? value, double[] expected) => value != null && value.Length == expected.Length &&
                    value.Zip(expected).All(pair => Math.Abs(pair.First - pair.Second) < 1e-10);
                Check(Equal(reopened.Load(false), [0.2, 0.3, 0.5]) && Equal(reopened.Load(true), [0.25, 0.5, 0.25]), "Separate layouts lost");
                Check(!store.Save(false, [0, 1, 2]) && !store.Save(false, [double.NaN, 1, 2]) &&
                    !store.Save(false, [double.PositiveInfinity, 1, 2]) && !store.Save(false, [1, 2]) &&
                    !store.Save(false, null), "Invalid widths accepted");
                Check(Equal(reopened.Load(false), [0.2, 0.3, 0.5]), "Invalid save replaced valid layout");
                var path = Path.Combine(root, "Layout", "items-columns-v1.json");
                foreach (var invalid in new[] { "not json", "[0,1,2]", "[-1,1,2]", "[1,2]", "null", "[1e308,1,1]", new string(' ', 4097) })
                {
                    File.WriteAllText(path, invalid);
                    Check(reopened.Load(false) == null, "Invalid file loaded");
                    Check(Equal(reopened.Load(true), [0.25, 0.5, 0.25]), "Corrupt item file affected enemies");
                }
                Check(store.Save(false, [4, 2, 4]) && Equal(reopened.Load(false), [0.4, 0.2, 0.4]), "Could not recover preference");
                Check(Directory.GetFiles(Path.Combine(root, "Layout")).Length == 2, "Temporary files remain");
                var blocked = Path.Combine(root, "blocked");
                File.WriteAllText(blocked, "not a directory");
                var unavailable = new EncyclopediaLayoutPreferences(blocked);
                Check(!unavailable.Save(false, [1, 2, 3]) && unavailable.Load(false) == null, "Unavailable preference path not handled");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
    }
}
