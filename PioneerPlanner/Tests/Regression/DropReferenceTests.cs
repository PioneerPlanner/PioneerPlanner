using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void DropReferenceTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        Run("Drops: canonical reverse index, scope and exact duplicate handling", () =>
        {
            Check(catalog.Drops.Available && catalog.Drops.RawCount == 5636 && catalog.Drops.Count == 5549 && catalog.Drops.TechnicalRows.Count == 80 && catalog.Drops.ItemCount == 332, "Unexpected drop coverage");
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "drops_standard.json")));
            var normal = doc.RootElement.GetProperty("Normal");
            foreach (var mode in doc.RootElement.EnumerateObject())
                Check(JsonElement.DeepEquals(normal, mode.Value), "Mode tables now differ: review indexing policy");
            int count = 0;
            foreach (var item in catalog.All)
            {
                var rows = catalog.Drops.ForItem(item.Id);
                count += rows.Count;
                Check(rows.All(r => r.ItemId == item.Id && r.Episode is 1 or 2), "Incorrect canonical reference or episode");
                Check(rows.Distinct().Count() == rows.Count, "Duplicate reference");
            }
            Check(count == catalog.Drops.Count, "Missing index references");
        });
        Run("Drops: known sources, Ultimate name and raw fraction", () =>
        {
            var rows = catalog.Drops.ForItem("004500");
            Check(rows.Count == 4 && rows.All(r => r.Episode == 1 && r.Difficulty == "Ultimate" && r.SourceId == "HILDEBLUE" && r.EnemyName == "Hildetorr" && r.Fraction == "1/2"), "Frozen Shooter source changed");
            Check(rows.Select(r => r.SectionId).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "Greennill", "Purplenum", "Whitill", "Yellowboze" }), "Frozen Shooter IDs changed");
            Check(catalog.Drops.ForItem("0200").Count > 0 && catalog.Drops.ForItem("020000").SequenceEqual(catalog.Drops.ForItem("0200")), "Packed MAG references failed");
            Check(catalog.Drops.ForItem("030F00").Any(r => r.SourceId.StartsWith("Box-", StringComparison.Ordinal)), "AddSlot box reference missing");
            Check(catalog.Drops.ForItem("030A02").Any(r => r.Episode == 2 && r.Difficulty == "Normal" && r.SectionId == "Bluefull" && r.SourceId == "HILDEBLUE" && r.Fraction == "7/2147483648"), "64-bit raw drop fraction lost");
            Check(catalog.Drops.ForItem("invalid").Count == 0, "Invalid item accepted");
        });
        Run("Drops: combined filters, canonical section order and unchanged raw rows", () =>
        {
            var rows = catalog.Drops.ForItem("004500");
            var all = DropPresentation.Filter(rows);
            Check(all.Length == 4 && all.ToHashSet().SetEquals(rows), "Presentation changed raw references");
            var filtered = DropPresentation.Filter(rows, 1, "Ultimate", "Yellowboze", "  HILDETORR ");
            Check(filtered.Length == 1 && filtered[0].Fraction == "1/2", "Combined filter failed");
            Check(DropPresentation.Filter(rows, 2).Length == 0 && DropPresentation.Filter(rows, query: "no such enemy").Length == 0, "Empty result failed");
            Check(all.Select(r => r.SectionId).SequenceEqual(new[] { "Greennill", "Purplenum", "Yellowboze", "Whitill" }), "Section order changed");
            Check(all.All(r => r.SectionColor == GameConstants.SectionColors[Array.IndexOf(GameConstants.Sections, r.SectionId)]), "Section color mismatch");
        });
        Run("Drops: bounded pages and lossless episode/difficulty groups", () =>
        {
            var rows = catalog.All.Select(i => catalog.Drops.ForItem(i.Id)).OrderByDescending(r => r.Count).First();
            var sorted = DropPresentation.Filter(rows);
            Check(sorted.Length > DropPresentation.PageSize, "Missing large-table fixture");
            var pages = Enumerable.Range(0, DropPresentation.PageCount(sorted.Length)).Select(n => DropPresentation.Page(sorted, n)).ToArray();
            Check(pages.All(p => p.Sum(g => g.Rows.Count) <= DropPresentation.PageSize), "Page exceeds limit");
            Check(pages.SelectMany(p => p).SelectMany(g => g.Rows).SequenceEqual(sorted), "Missing or repeated references in pages");
            Check(pages.SelectMany(p => p).All(g => g.Rows.All(r => r.Episode == g.Episode && r.Difficulty == g.Difficulty)), "Wrong grouping");
            Check(DropPresentation.Page(Array.Empty<DropReference>(), 0).Length == 0, "Empty page not handled");
            Check(DropPresentation.Page(sorted, -1).SelectMany(g => g.Rows).SequenceEqual(pages[0].SelectMany(g => g.Rows)), "Negative page not clamped");
            Check(DropPresentation.Page(sorted, int.MaxValue).SelectMany(g => g.Rows).SequenceEqual(pages[^1].SelectMany(g => g.Rows)), "Last page not clamped");
            foreach (var key in new[] { "Drops.Details", "Drops.Difficulty", "Drops.Any", "Drops.Search", "Drops.Enemy", "Drops.RawRate", "Drops.FilteredCount", "Drops.NoMatches", "Drops.Page", "Drops.Previous", "Drops.Next" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing translation: " + key);
        });
        Run("Drops: differential local DAR reconstruction and coverage without extrapolation", () =>
        {
            var all = catalog.All.SelectMany(i => catalog.Drops.ForItem(i.Id)).ToArray();
            Check(all.Count(r => r.LocalDar.HasValue) == 3570, "Resolved local DAR coverage changed");
            Check(all.Count(r => r.SourceId.StartsWith("Box-", StringComparison.Ordinal)) == 1949, "Box coverage changed");
            Check(all.Count(r => !r.SourceId.StartsWith("Box-", StringComparison.Ordinal) && !r.LocalDar.HasValue) == 30, "Unknown DAR coverage changed");
            Check(all.Where(r => r.LocalDar.HasValue).All(r => r.LocalDar is >= 0 and <= 100 && r.IsEnemySource), "Unexpected DAR extrapolation");
            Check(catalog.Drops.ForItem("004500").All(r => r.LocalDar == 100 && r.RawRate == "1/2"), "Frozen Shooter raw reference changed");
            var dar = DropDar.Load(data);
            Check(dar.Find(1, "Hard", "Viridia", "BOOMA") == 28, "Exact DAR value changed");
            Check(dar.Find(1, "Hard", "Skyly", "BOOMA") == 28 && dar.Find(1, "Ultimate", "Viridia", "BOOMA") == 30, "Differential inheritance incorrect");
            var evil = catalog.Drops.ForItem("005100").Single();
            Check(evil is { Episode: 1, Difficulty: "Ultimate", SectionId: "Pinkal", SourceId: "BULCLAW", LocalDar: 45 }, "Evil Curst DAR mismatch");
            Check(all.Where(r => r.IsEnemySource && !r.LocalDar.HasValue).All(r => r.IsAcquisitionUnconfirmed), "Unexpected missing enemy DAR");
        });
        Run("Drops: optional DAR failure, invalid values and bilingual notes", () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Check(DropDar.Load(dir).Find(1, "Hard", "Viridia", "BOOMA") == null, "Missing DAR invented");
                string path = Path.Combine(dir, "common.json");
                File.WriteAllText(path, "not json");
                Check(DropDar.Load(dir).Find(1, "Hard", "Viridia", "BOOMA") == null, "Invalid DAR accepted");
                File.WriteAllText(path, """{"Ep1:Normal:Hard:Viridia":{"EnemyTypeDropProbs":{"BOOMA":0,"CLAW":101,"BULK":-1,"CANADINE":"30","CANANE":2.5}}}""");
                var dar = DropDar.Load(dir);
                Check(dar.Find(1, "Hard", "Viridia", "BOOMA") == 0, "Zero DAR lost");
                foreach (string source in new[] { "CLAW", "BULK", "CANADINE", "CANANE", "Box-Forest1" })
                    Check(dar.Find(1, "Hard", "Viridia", source) == null, "Invalid DAR accepted: " + source);
            }
            finally { Directory.Delete(dir, true); }
            foreach (string key in new[] { "Drops.DarKnown", "Drops.DarMissing", "Drops.DarBox" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing translation: " + key);
        });
        Run("Drops: differential DAR predecessor order, replacements and broken chains", () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // Deliberately shuffled JSON keys. Viridia Hard inherits Normal Viridia,
                // not the final Section ID of Normal. Other episodes and modes are isolated.
                File.WriteAllText(Path.Combine(dir, "common.json"), """
                    {
                      "Ep1:Normal:Hard:Skyly":{},
                      "Ep1:Normal:Normal:Skyly":{"EnemyTypeDropProbs":{"BOOMA":55}},
                      "Ep1:Normal:Normal:Viridia":{"EnemyTypeDropProbs":{"BOOMA":28,"CLAW":42}},
                      "Ep1:Normal:Normal:Greennill":{},
                      "Ep1:Normal:Normal:Bluefull":{},
                      "Ep1:Normal:Hard:Viridia":{},
                      "Ep1:Normal:Hard:Greennill":{"EnemyTypeDropProbs":null},
                      "Ep1:Normal:Hard:Bluefull":{"EnemyTypeDropProbs":{"BOOMA":0}},
                      "Ep1:Normal:Hard:Pinkal":{},
                      "Ep1:Normal:Hard:Redria":{"EnemyTypeDropProbs":{"BOOMA":60}},
                      "Ep1:Normal:Hard:Oran":{},
                      "Ep1:Challenge:Normal:Viridia":{"EnemyTypeDropProbs":{"BOOMA":7}},
                      "Ep2:Normal:Normal:Viridia":{},
                      "Ep2:Normal:Hard:Viridia":{}
                    }
                    """);
                var dar = DropDar.Load(dir);
                Check(dar.Find(1, "Normal", "Greennill", "BOOMA") == 28 && dar.Find(1, "Normal", "Greennill", "CLAW") == 42, "Section inheritance failed");
                Check(dar.Find(1, "Normal", "Bluefull", "BOOMA") == 55 && dar.Find(1, "Normal", "Bluefull", "CLAW") == null, "Explicit map was incorrectly merged");
                Check(dar.Find(1, "Hard", "Viridia", "BOOMA") == 28, "Wrong difficulty predecessor or mode leak");
                Check(dar.Find(1, "Hard", "Skyly", "BOOMA") == null, "Malformed map did not break chain");
                Check(dar.Find(1, "Hard", "Bluefull", "BOOMA") == 0, "Explicit zero lost");
                Check(dar.Find(1, "Hard", "Pinkal", "BOOMA") == null, "Absent table did not break chain");
                Check(dar.Find(1, "Hard", "Oran", "BOOMA") == 60, "Explicit map did not restart chain");
                Check(dar.Find(2, "Normal", "Viridia", "BOOMA") == null && dar.Find(2, "Hard", "Viridia", "BOOMA") == null, "Cross-episode inheritance");
            }
            finally { Directory.Delete(dir, true); }
        });
        Run("Drops: visual difficulty groups and active-filter summary", () =>
        {
            Check(DropPresentation.Difficulties.Select(DropPresentation.DifficultyColor).Distinct().Count() == 4, "Difficulty colors not distinct");
            Check(DropPresentation.DifficultyColor("unknown") == "#ACC2D6", "Unknown difficulty color not neutral");
            Check(DropPresentation.ActiveFilterCount(null, "", null, "  ") == 0, "Empty filters counted as active");
            Check(DropPresentation.ActiveFilterCount(1, "Ultimate", "Yellowboze", "Hildetorr") == 4, "Combined filters not counted");
            Check(DropPresentation.ActiveFilterCount(null, "", "Yellowboze", "") == 1, "Section filter count wrong");
            var groups = DropPresentation.Page(DropPresentation.Filter(catalog.Drops.ForItem("004500")), 0);
            Check(groups.Length == 1 && groups[0].DifficultyColor == DropPresentation.DifficultyColor("Ultimate") && groups[0].Rows.Count == 4, "Visual group changed source rows");
            foreach (var key in new[] { "Drops.Filters", "Drops.FiltersActive" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing translation: " + key);
        });
        Run("Drops: full raw-table identity and exact context reconciliation", () =>
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "drops_standard.json")));
            using var enemyDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "enemies.json")));
            var names = enemyDoc.RootElement.GetProperty("enemyDefinitions").EnumerateArray()
                .ToDictionary(e => e.GetProperty("id").GetString()!, e => e.Clone(), StringComparer.Ordinal);
            var raw = new System.Collections.Generic.HashSet<(string Item, int Episode, string Difficulty, string Section, string Source, string Fraction, string Name)>();
            int rawCount = 0;
            foreach (var ep in doc.RootElement.GetProperty("Normal").EnumerateObject())
            foreach (var difficulty in ep.Value.EnumerateObject())
            foreach (var section in difficulty.Value.EnumerateObject())
            foreach (var source in section.Value.EnumerateObject())
            foreach (var row in source.Value.EnumerateArray())
            {
                int episode = ep.Name == "Episode1" ? 1 : ep.Name == "Episode2" ? 2 : 0;
                Check(episode != 0, "Unknown episode in source table");
                string key = row[1].GetInt32().ToString("X6", System.Globalization.CultureInfo.InvariantCulture);
                if (key.StartsWith("02", StringComparison.Ordinal)) key = key[..4];
                string name = source.Name.StartsWith("Box-", StringComparison.Ordinal) ? source.Name
                    : names[source.Name].GetProperty(difficulty.Name == "Ultimate" ? "ultimateName" : "name").GetString()!;
                raw.Add((key, episode, difficulty.Name, section.Name, source.Name, row[0].GetString()!, name));
                rawCount++;
            }
            var actual = catalog.All.SelectMany(i => catalog.Drops.ForItem(i.Id)).Concat(catalog.Drops.TechnicalRows).Select(r =>
                (r.ItemId, r.Episode, r.Difficulty, r.SectionId, r.SourceId, r.Fraction, r.EnemyName)).ToArray();
            Check(rawCount == catalog.Drops.RawCount && raw.Count == actual.Length && raw.SetEquals(actual),
                "Raw table and reverse index differ");
        });
        Run("Drops: exhaustive context filters and pagination for every catalog item", () =>
        {
            int tested = 0;
            foreach (var item in catalog.All)
            {
                var rows = catalog.Drops.ForItem(item.Id);
                var sorted = DropPresentation.Filter(rows);
                Check(sorted.Length == rows.Count && sorted.ToHashSet().SetEquals(rows), "Unfiltered rows changed: " + item.Id);
                var pages = Enumerable.Range(0, DropPresentation.PageCount(sorted.Length))
                    .SelectMany(p => DropPresentation.Page(sorted, p)).SelectMany(g => g.Rows).ToArray();
                Check(pages.SequenceEqual(sorted), "Pagination lost or repeated rows: " + item.Id);
                foreach (var group in sorted.GroupBy(r => (r.Episode, r.Difficulty, r.SectionId)))
                {
                    var filtered = DropPresentation.Filter(rows, group.Key.Episode, group.Key.Difficulty, group.Key.SectionId);
                    Check(filtered.SequenceEqual(group), "Context filter mismatch: " + item.Id);
                    var filteredPages = Enumerable.Range(0, DropPresentation.PageCount(filtered.Length))
                        .SelectMany(p => DropPresentation.Page(filtered, p)).SelectMany(g => g.Rows).ToArray();
                    Check(filteredPages.SequenceEqual(filtered), "Filtered pagination mismatch: " + item.Id);
                    foreach (var source in group.Select(r => r.SourceId).Distinct(StringComparer.Ordinal))
                    {
                        var expected = group.Where(r => r.SourceId.Contains(source, StringComparison.OrdinalIgnoreCase)
                            || r.Source.Contains(source, StringComparison.OrdinalIgnoreCase)
                            || r.EnemyName.Contains(source, StringComparison.OrdinalIgnoreCase));
                        Check(DropPresentation.Filter(rows, group.Key.Episode, group.Key.Difficulty, group.Key.SectionId, source).SequenceEqual(expected),
                            "Source search mismatch: " + item.Id);
                    }
                    tested++;
                }
            }
            Check(tested > 0, "No drop contexts tested");
        });
        Run("Drops: missing data and bilingual scope warnings", () =>
        {
            var missing = DropReferences.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), catalog);
            Check(!missing.Available && missing.ForItem("004500").Count == 0, "Missing table treated as valid");
            foreach (var key in new[] { "Drops.Title", "Drops.Note", "Drops.Unavailable", "Drops.None", "Drops.Count", "Drops.Episode", "Drops.Box", "Drops.Difficulty.Hard", "Drops.Difficulty.VeryHard" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing translation: " + key);
        });
    }
}
