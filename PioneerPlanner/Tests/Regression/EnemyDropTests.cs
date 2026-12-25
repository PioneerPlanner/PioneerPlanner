using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void EnemyDropTests(string data)
    {
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        Run("Enemy drops: exact JSON identity, complete reverse index and episode isolation", () =>
        {
            Check(items.Drops.Available, "Missing drop table");
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "drops_standard.json")));
            var expected = new HashSet<(string Enemy, int Episode, string Difficulty, string Section, string Item, string Fraction)>();
            foreach (var episode in doc.RootElement.GetProperty("Normal").EnumerateObject())
            foreach (var difficulty in episode.Value.EnumerateObject())
            foreach (var section in difficulty.Value.EnumerateObject())
            foreach (var source in section.Value.EnumerateObject())
            {
                if (source.Name.StartsWith("Box-", StringComparison.Ordinal)) continue;
                int ep = episode.Name == "Episode1" ? 1 : 2;
                foreach (var row in source.Value.EnumerateArray())
                {
                    var item = items.FindPacked(row[1].GetInt32());
                    Check(item != null, "Missing drop item");
                    expected.Add((source.Name, ep, difficulty.Name, section.Name, item!.Id, row[0].GetString()!));
                }
            }
            var actual = new HashSet<(string Enemy, int Episode, string Difficulty, string Section, string Item, string Fraction)>();
            int contexts = 0;
            foreach (var enemy in enemies.Definitions)
            foreach (var episode in new[] { 1, 2 })
            foreach (var difficulty in EnemyCatalog.Difficulties)
            {
                var rows = items.Drops.ForEnemy(enemy.Id, episode, difficulty);
                if (rows.Count > 0) contexts++;
                Check(enemy.Episodes.Contains(episode) || rows.Count == 0, "Enemy outside episode");
                foreach (var r in rows)
                {
                    Check(r.SourceId == enemy.Id && r.Episode == episode && r.Difficulty == difficulty, "Context leaked");
                    Check(r.EnemyName == enemy.DisplayName(difficulty), "Wrong alias");
                    Check(items.Drops.ForItem(r.ItemId).Contains(r), "Reverse link missing");
                    Check(actual.Add((r.SourceId, r.Episode, r.Difficulty, r.SectionId, r.ItemId, r.Fraction)), "Duplicate enemy reference");
                }
            }
            Check(contexts == 370 && actual.Count == 3600, "Incomplete player index");
            foreach (var r in items.Drops.TechnicalRows)
                Check(actual.Add((r.SourceId, r.Episode, r.Difficulty, r.SectionId, r.ItemId, r.Fraction)), "Technical row leaked into player index");
            Check(actual.Count == 3680 && actual.SetEquals(expected), "Incomplete raw enemy index");
        });
        Run("Enemy drops: Frozen Shooter, missing contexts and bilingual item labels", () =>
        {
            var rows = items.Drops.ForEnemy("HILDEBLUE", 1, "Ultimate").Where(r => r.ItemId == "004500").ToArray();
            Check(rows.Length == 4 && rows.All(r => r.Fraction == "1/2" && r.EnemyName == "Hildetorr"), "Frozen Shooter enemy link changed");
            Check(rows.Select(r => r.SectionId).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "Greennill", "Purplenum", "Whitill", "Yellowboze" }), "Wrong Section IDs");
            Check(items.Drops.ForEnemy("HILDEBLUE", 1, "Normal").All(r => r.ItemId != "004500"), "Difficulty leaked");
            Check(items.Drops.ForEnemy("UNKNOWN", 1, "Ultimate").Count == 0 && DropReferences.Empty.ForEnemy("HILDEBLUE",1,"Ultimate").Count == 0, "Missing data fabricated");
            Check(items.Drops.ForEnemy("Box-Forest1",1,"Ultimate").Count == 0, "Box treated as monster");
            foreach (var r in rows)
                Check(!string.IsNullOrWhiteSpace(items.Find(r.ItemId)?.Name(true)) && !string.IsNullOrWhiteSpace(items.Find(r.ItemId)?.Name(false)), "Missing localized item name");
            foreach (var key in new[] { "Enemies.Drops.Title", "Enemies.Drops.Item", "Enemies.Drops.None" })
                Check(Loc.T(key,true) != key && Loc.T(key,false) != key, "Missing translation");
        });
    }
}
