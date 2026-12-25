using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void FinalAuditTests(string data)
    {
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        var table = new DropTableCatalog(items, enemies);

        Run("Catalog: index preserves every reference in canonical order", () =>
        {
            var groups=table.Rows.GroupBy(r=>r.Item.Id,StringComparer.Ordinal).ToArray();
            Check(table.UniqueItems.SequenceEqual(groups.Select(g=>g.First())), "Distinct items");
            foreach(var group in groups) Check(table.ForItem(group.Key).SequenceEqual(group),group.Key);
            Check(!table.ForItem("missing").Any(),"Unknown item");
        });
        Run("Catalog: live priorities preserve both language orders", () =>
        {
            var marks=new FarmCollection();
            foreach(var row in table.UniqueItems.Take(7)) marks.SetPriority(row.Item.Id,true);
            marks.SetOwned(table.UniqueItems[0].Item.Id,true);
            foreach(bool fr in new[]{true,false})
            foreach(bool owned in new[]{true,false})
            {
                var old=table.Rows.GroupBy(r=>r.Item.Id).Select(g=>g.First())
                    .OrderBy(r=>r.ItemName(fr),StringComparer.CurrentCultureIgnoreCase).ThenBy(r=>r.Item.Id,StringComparer.Ordinal)
                    .Where(r=>marks.IsPriority(r.Item.Id) && (owned || !marks.IsOwned(r.Item.Id)));
                Check(old.SequenceEqual(FarmObjectiveCatalog.Objectives(table,marks,fr,owned)),"Order");
            }
        });
        Run("Navigation: localized back shortcut and backup scope", () =>
        {
            foreach(var key in new[]{"Drops.BackHint","Nav.Back","Backup.Hint"})
                Check(Loc.T(key,true)!=Loc.T(key,false) && Loc.T(key,true)!=key && Loc.T(key,false)!=key,key);
        });
        Run("Release audit: raw technical sources stay inspectable without duplicate farm targets", () =>
        {
            var raw = items.Drops.TechnicalRows;
            Check(raw.Count == 80 && table.Rows.Count + raw.Count == 5629, "Reference totals changed");
            foreach (var (technical, target) in new[] { ("MERICARAND", "MERICAROL"), ("BARBA_RAY_JOINT", "BARBA_RAY") })
            {
                Check(enemies.Definitions.Any(e => e.Id == technical), "Technical definition missing");
                foreach (string difficulty in EnemyCatalog.Difficulties)
                {
                    var visible = enemies.Browse(2, difficulty, null);
                    Check(!visible.Any(e => e.Id == technical) && visible.Count(e => e.Id == target) == 1, "Bestiary alias");
                    Check(items.Drops.ForEnemy(technical, 2, difficulty).Count == 0, "Technical reverse link");
                    foreach (string section in GameConstants.Sections)
                    {
                        var r = raw.Single(x => x.SourceId == technical && x.Episode == 2 &&
                            x.Difficulty == difficulty && x.SectionId == section);
                        var player = items.Drops.ForEnemy(target, 2, difficulty).Single(x => x.SectionId == section);
                        Check(r.ItemId == player.ItemId && r.RawRate == player.RawRate && r.LocalDar == player.LocalDar,
                            "Technical row differs from its counterpart. Review source policy.");
                        Check(r.CalculatedProbability == null && player.CalculatedProbability.HasValue, "Technical target given a rate");
                        var rows = items.Drops.ForItem(r.ItemId);
                        Check(!rows.Contains(r) && rows.Contains(player), "Item source mismatch");
                        foreach (bool best in new[] { false, true })
                        {
                            var goals = FarmObjectiveCatalog.Sources(table, r.ItemId, section, best);
                            Check(!goals.Any(x => x.Reference.IsTechnical) && goals.Count(x => x.Reference == player) == 1, "Goal source mismatch");
                        }
                    }
                }
            }
        });
        Run("Release audit: GC farm witnesses, distinct monsters and zones", () =>
        {
            var yellow = table.Filter(2, "Ultimate", section: "Yellowboze");
            foreach (var (id, name, num, den) in new[] {
                ("MERICAROL", "ASUKA", 13, 5120), ("BARBA_RAY", "GOD HAND", 7, 256)
            })
            {
                var row = yellow.Single(x => x.Reference.SourceId == id);
                Check(row.Item.EnglishName == name && row.Reference.CalculatedProbability == ((decimal)num, (decimal)den), "Incorrect farm witness " + name);
            }
            Check(yellow.Single(x => x.Reference.SourceId == "MERICUS").Item.EnglishName == "MONKEY KING BAR" &&
                yellow.Single(x => x.Reference.SourceId == "MERIKLE").Item.EnglishName == "TWIN BLAZE", "Distinct enemies merged");
            Check(table.Rows.Count(r => r.Zone == "Mines" && r.Reference.SourceId == "CANADINE_GROUP") == 38, "Group misplaced");
            Check(table.Rows.Count(r => r.Zone == "Mines" && r.Reference.SourceId == "CANADINE") == 38, "Solo variant lost");
            Check(table.Rows.All(r => r.Zone != EnemyCatalog.OtherZone), "Unclassified farm source");
            Check(table.Rows.Where(x => x.Reference.SourceId == "PAN_ARMS" && x.Reference.Episode == 1 && x.Reference.Difficulty == "Normal")
                .Count(x => x.Reference.CalculatedProbability == (81m, 160m)) == 10, "Pan Arms rate changed");
            foreach (var id in new[] { "HIDOOM", "MIGIUM" })
                Check(table.Rows.Count(x => x.Reference.SourceId == id && x.Reference.Episode == 2 &&
                    x.Reference.Difficulty == "Normal" && x.Reference.CalculatedProbability == (81m, 320m)) == 10, "Trimate rate changed");
        });
        Run("Release audit: backup checksum rejects valid-looking changes before restore", () =>
        {
            string root = Directory.CreateTempSubdirectory("PP-Integrity-").FullName;
            try
            {
                var characters = new CharacterService(Path.Combine(root, "Saves"));
                characters.AddCharacter(new Character { Name = "Témoin", Level = 125 });
                new FarmCollection(root).SetPriority("004500", true);
                var snap = LocalBackupService.Capture(root, "fr");
                var path = Path.Combine(root, "test.ppbackup");
                LocalBackupService.Write(path, snap);
                string original = File.ReadAllText(path);
                Check(LocalBackupService.Read(path) == snap, "Round trip");
                Check(JsonSerializer.Deserialize<LocalBackupService.Snapshot>(original) == snap, "Previous reader compatibility");
                foreach (var field in new[] { "CharactersJson", "CollectionJson", "Language", "ContentSha256" })
                {
                    var json = JsonNode.Parse(original)!.AsObject();
                    Check(json["ContentSha256"]!.GetValue<string>().Length == 64, "Missing checksum");
                    json[field] = field switch {
                        "CharactersJson" => "[]", "CollectionJson" => FarmCollection.EmptyJson,
                        "Language" => "en", _ => new string('0', 64)
                    };
                    File.WriteAllText(path, json.ToJsonString());
                    Throws<InvalidDataException>(() => LocalBackupService.Read(path));
                }
                Check(LocalBackupService.Capture(root, "fr") == snap, "Read changed a profile");
                Check(!Directory.Exists(Path.Combine(root, "Recovery")), "Recovery created while reading");
                Check(Loc.T("Backup.Integrity", true) != Loc.T("Backup.Integrity", false), "Missing translation");
            }
            finally { Directory.Delete(root, true); }
        });
        Run("Release audit: legacy archives and new recovery files", () =>
        {
            string root = Directory.CreateTempSubdirectory("PP-Legacy-").FullName;
            try
            {
                var path = Path.Combine(root, "old.ppbackup");
                foreach (var snap in new[] { new LocalBackupService.Snapshot(1, "[]", "fr"),
                    new LocalBackupService.Snapshot(2, "[]", "en", FarmCollection.EmptyJson) })
                {
                    File.WriteAllText(path, JsonSerializer.Serialize(snap));
                    Check(LocalBackupService.Read(path) == snap, "Legacy snapshot rejected");
                    var before = LocalBackupService.Capture(root, "en");
                    var recovery = LocalBackupService.Restore(root, snap, "en");
                    Check(LocalBackupService.Read(recovery) == before, "Recovery changed");
                    var json = JsonNode.Parse(File.ReadAllText(recovery))!.AsObject();
                    Check(json.ContainsKey("ContentSha256"), "No checksum on recovery");
                    json["ContentSha256"] = null;
                    File.WriteAllText(path, json.ToJsonString());
                    Throws<InvalidDataException>(() => LocalBackupService.Read(path));
                }
            }
            finally { Directory.Delete(root, true); }
        });
    }
}
