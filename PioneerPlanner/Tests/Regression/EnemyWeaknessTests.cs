using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void EnemyWeaknessTests(string data)
    {
        Run("Enemies: elemental weakness, ties, high resistances and unknown values", () =>
        {
            Check(EnemyCatalog.WeakestElements(80, 0, 40)!.SequenceEqual(new[]{"EIC"}), "Ice weakness");
            Check(EnemyCatalog.WeakestElements(0, 0, 80)!.SequenceEqual(new[]{"EFR", "EIC"}), "Two-way tie lost");
            Check(EnemyCatalog.WeakestElements(70, 70, 70)!.SequenceEqual(new[]{"EFR", "EIC", "ETH"}), "Three-way tie lost");
            Check(EnemyCatalog.WeakestElements(1000, 100, 1000)!.SequenceEqual(new[]{"EIC"}), "High raw resistance clamped");
            Check(EnemyCatalog.WeakestElements(null, 0, 80) == null && EnemyCatalog.WeakestElements(0, null, 0) == null && EnemyCatalog.WeakestElements(0, 0, null) == null, "Missing values fabricated");
            Check(Loc.T("Enemies.Element.EIC", true) == "Glace" && Loc.T("Enemies.Element.EIC", false) == "Ice", "Localization missing");
        });
        Run("Enemies: elemental minima independently checked in all 1000 contexts", () =>
        {
            var path = Path.Combine(data, "enemies.json");
            var catalog = EnemyCatalog.Load(path);
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var tables = doc.RootElement.GetProperty("tables");
            int contexts = 0, unknown = 0;
            var keys = new[] {"EFR", "EIC", "ETH"};
            foreach (var raw in doc.RootElement.GetProperty("enemyDefinitions").EnumerateArray())
            {
                var enemy = catalog.Definitions.Single(e => e.Id == raw.GetProperty("id").GetString());
                foreach (var ep in enemy.Episodes)
                foreach (var mode in EnemyCatalog.Modes)
                foreach (var diff in EnemyCatalog.Difficulties)
                {
                    var indexes = raw.GetProperty("resistIndexes");
                    var rows = tables.GetProperty($"Ep{ep}:{mode}").GetProperty(diff).EnumerateArray().ToDictionary(r => r.GetProperty("index").GetInt32());
                    string[]? expected = null;
                    if (indexes.GetArrayLength() == 1 && rows.TryGetValue(indexes[0].GetInt32(), out var row) && row.TryGetProperty("resist", out var res) && keys.All(k => res.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out _)))
                    {
                        int min = keys.Min(k => res.GetProperty(k).GetInt32());
                        expected = keys.Where(k => res.GetProperty(k).GetInt32() == min).ToArray();
                    }
                    var actual = catalog.WeakestElements(enemy, ep, mode, diff);
                    Check(expected == null ? actual == null : actual != null && actual.SequenceEqual(expected), $"Weakness mismatch {enemy.Id}/{ep}/{mode}/{diff}");
                    contexts++; if (expected == null) unknown++;
                }
            }
            Check(contexts == 1000 && unknown == 24, "Context or missing-data coverage changed");
            var hilde = catalog.Definitions.Single(e => e.Id == "HILDEBEAR");
            foreach (var mode in EnemyCatalog.Modes)
                Check(catalog.WeakestElements(hilde, 1, mode, "Normal")!.SequenceEqual(new[]{"EIC"}) && catalog.Value(hilde, 1, mode, "Normal", "EIC", true) == 0, "Hildebear reference changed");
        });
    }
}
