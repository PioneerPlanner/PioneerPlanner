using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void BackupHardeningTests(string data, JsonElement magCatalog)
    {
        void WithTemporaryProfile(Action<string, string, CharacterService> test)
        {
            string root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-v221-" + Guid.NewGuid().ToString("N"));
            try
            {
                var service = new CharacterService(Path.Combine(root, "Saves"));
                service.AddCharacter(new Character { Name = "Témoin", Level = 124 });
                test(root, Path.Combine(root, "Saves", "characters.json"), service);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        Run("Backup: nested duplicate rejected before restore", () => WithTemporaryProfile((root,roster,service) =>
        {
            var before=File.ReadAllBytes(roster);
            var snap=LocalBackupService.Capture(root,"fr");
            string bad=snap.CharactersJson.Insert(snap.CharactersJson.IndexOf('{')+1,
                @" ""Unknown"":{""Level"":1,""Level"":2},");
            Throws<InvalidDataException>(()=>LocalBackupService.Restore(root,snap with { CharactersJson=bad },"fr"));
            Check(before.SequenceEqual(File.ReadAllBytes(roster)) && !Directory.Exists(Path.Combine(root,"Recovery")),"Profile changed");
        }));
        Run("Backup hardening N01: strict decoding, historical BOMs and exact quarantine", () => WithTemporaryProfile((root, roster, service) =>
        {
            var snapshot = LocalBackupService.Capture(root, "fr");
            string json = JsonSerializer.Serialize(service.LoadCharacters(), new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            foreach (Encoding encoding in new Encoding[] { new UTF8Encoding(false, true), new UTF8Encoding(true, true),
                new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true),
                new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true) })
            {
                File.WriteAllBytes(roster, encoding.GetPreamble().Concat(encoding.GetBytes(json)).ToArray());
                Check(service.LoadCharacters().Single().Name == "Témoin", "Valid legacy encoding rejected");
                Check(CharacterSaveValidation.Parse(LocalBackupService.Capture(root, "fr").CharactersJson).Single().Name == "Témoin", "Name changed in recovery");
                string backup = Path.Combine(root, "legacy.ppbackup");
                File.WriteAllBytes(backup, encoding.GetPreamble().Concat(encoding.GetBytes(JsonSerializer.Serialize(snapshot))).ToArray());
                Check(LocalBackupService.Read(backup) == snapshot, "Valid backup BOM rejected");
            }
            var stale = service.LoadCharacters().Single();
            var broken = Encoding.UTF8.GetBytes(json);
            int marker = Array.IndexOf(broken, (byte)0xC3);
            Check(marker >= 0, "Accent test witness missing"); broken[marker] = 0xFF;
            File.WriteAllBytes(roster, broken);
            Throws<InvalidDataException>(() => service.LoadCharacters());
            stale.Level++; Throws<InvalidDataException>(() => service.UpdateCharacter(stale));
            Throws<InvalidDataException>(() => LocalBackupService.Capture(root, "fr"));
            Check(broken.SequenceEqual(File.ReadAllBytes(roster)), "Invalid bytes changed");
            Throws<OperationCanceledException>(() => LocalBackupService.Restore(root, snapshot, "fr", _ => false));
            string recovery = LocalBackupService.Restore(root, snapshot, "fr", _ => true);
            Check(broken.SequenceEqual(File.ReadAllBytes(Path.Combine(recovery, "characters.json"))) &&
                service.LoadCharacters().Single().Name == "Témoin", "Invalid original not preserved exactly");
            var external = Path.Combine(root, "broken.ppbackup");
            var rawBackup = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot));
            int language = JsonSerializer.Serialize(snapshot).LastIndexOf("fr", StringComparison.Ordinal);
            Check(language >= 0, "Backup language test witness missing"); rawBackup[language] = 0xFF;
            File.WriteAllBytes(external, rawBackup);
            Throws<InvalidDataException>(() => LocalBackupService.Read(external));
            // A BOM must never switch the reader to a permissive decoder.
            File.WriteAllBytes(roster, new byte[] { 0xFF, 0xFE, 0x00, 0xD8 });
            Throws<InvalidDataException>(() => service.LoadCharacters());
        }));

        Run("Backup hardening S03: oversized originals, V1 preservation and streamed rollback", () => WithTemporaryProfile((root, roster, service) =>
        {
            var snapshot = LocalBackupService.Capture(root, "fr");
            string collection = FarmCollection.SavePath(root), lang = Path.Combine(root, "language.txt");
            var oversized = new byte[FarmCollection.MaxBytes + 1]; oversized[^1] = 0xFF;
            File.WriteAllBytes(collection, oversized);
            var oldRoster = File.ReadAllBytes(roster);
            var legacy = new LocalBackupService.Snapshot(1, "[]", "en");
            bool prompted = false;
            Throws<OperationCanceledException>(() => LocalBackupService.Restore(root, legacy, "fr", _ => { prompted = true; return false; }));
            Check(prompted && oldRoster.SequenceEqual(File.ReadAllBytes(roster)) && oversized.SequenceEqual(File.ReadAllBytes(collection)), "Refusal did not preserve data");
            // Inject a blocked quarantine destination, before any managed write.
            Throws<IOException>(() => LocalBackupService.Restore(root, snapshot, "fr", p => { Directory.CreateDirectory(p); return true; }));
            Check(oldRoster.SequenceEqual(File.ReadAllBytes(roster)) && oversized.SequenceEqual(File.ReadAllBytes(collection)) && !File.Exists(lang), "Failed recovery modified data");
            // Simulate an actual failed source copy after the roster has been copied.
            FileStream? blocked = null;
            try
            {
                Throws<IOException>(() => LocalBackupService.Restore(root, snapshot, "fr", _ =>
                {
                    blocked = new FileStream(collection, FileMode.Open, FileAccess.Read, FileShare.None);
                    return true;
                }));
            }
            finally { blocked?.Dispose(); }
            Check(oldRoster.SequenceEqual(File.ReadAllBytes(roster)) && oversized.SequenceEqual(File.ReadAllBytes(collection)) && !File.Exists(lang), "Copy failure changed managed data");
            string recovery = LocalBackupService.Restore(root, legacy, "fr", _ => true);
            Check(oversized.SequenceEqual(File.ReadAllBytes(collection)) && oversized.SequenceEqual(File.ReadAllBytes(Path.Combine(recovery, "collection-v1.json"))), "V1 altered oversized collection");
            var emptyRoster = File.ReadAllBytes(roster);
            File.Delete(lang); Directory.CreateDirectory(lang);
            Throws<IOException>(() => LocalBackupService.Restore(root, snapshot, "en", _ => true));
            Check(oversized.SequenceEqual(File.ReadAllBytes(collection)) && emptyRoster.SequenceEqual(File.ReadAllBytes(roster)), "Streamed rollback failed");
            Directory.Delete(lang);
            recovery = LocalBackupService.Restore(root, snapshot, "en", _ => true);
            Check(oversized.SequenceEqual(File.ReadAllBytes(Path.Combine(recovery, "collection-v1.json"))) &&
                LocalBackupService.Capture(root, "fr") == snapshot, "V2 recovery failed");
        }));

        Run("Backup hardening N02: actual UTF-8 size before MAG replacement", () => WithTemporaryProfile((root, roster, service) =>
        {
            string path = Path.Combine(root, "simulation.json");
            var save = new SavedMag { State = Fresh(), Undo = new[] { Fresh() }, History = new[] { "Témoin" } };
            MagSaveService.Write(path, save);
            Check(MagSaveService.Read(path, magCatalog, "Invalid save").History.Single() == "Témoin", "Valid MAG export not readable");
            var options = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };
            save.History[0] = "";
            int overhead = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(save, options));
            save.History[0] = new string('a', checked((int)MagSaveService.MaxBytes) - overhead);
            MagSaveService.Write(path, save);
            Check(new FileInfo(path).Length == MagSaveService.MaxBytes && MagSaveService.Read(path, magCatalog, "Invalid save").History[0].Length == save.History[0].Length, "Exact limit not readable");
            var before = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path));
            save.History[0] += "é";
            Throws<InvalidDataException>(() => MagSaveService.Write(path, save));
            Check(before.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))), "Oversized replacement altered file");
        }));

        Run("Backup hardening N03: duplicate envelope fields rejected", () => WithTemporaryProfile((root, roster, service) =>
        {
            var snapshot = LocalBackupService.Capture(root, "fr");
            string path = Path.Combine(root, "duplicate.ppbackup");
            var json = JsonSerializer.Serialize(snapshot);
            foreach (var duplicate in new[] { "\"CollectionJson\":null", "\"CharactersJson\":\"[]\"", "\"Language\":\"en\"", "\"SchemaVersion\":1" })
            {
                File.WriteAllText(path, json[..^1] + "," + duplicate + "}");
                Throws<InvalidDataException>(() => LocalBackupService.Read(path));
            }
            File.WriteAllText(path, "{\"SchemaVersion\":1,\"CharactersJson\":\"[]\",\"Language\":\"fr\"}");
            Check(LocalBackupService.Read(path).SchemaVersion == 1, "Legacy format rejected");
        }));

        Run("Backup hardening N04: out-of-catalog marks reported, preserved and not counted as drops", () => WithTemporaryProfile((root, roster, service) =>
        {
            var drops = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json")).Drops;
            Check(drops.Available && drops.ForItem("000707").Count > 0 && drops.ForItem("00FFFF").Count == 0, "Missing catalog witnesses");
            const string marks = "{\"Version\":2,\"Owned\":[\"000707\",\"00FFFF\"],\"Priorities\":[\"00FFFF\"]}";
            Check(FarmCollection.CountOutsideCatalog(marks, drops) == (1, 1) && FarmCollection.ValidateBackup(marks) == (2, 1), "Outside marks not distinguished");
            var snapshot = LocalBackupService.Capture(root, "fr") with { CollectionJson = marks };
            LocalBackupService.Restore(root, snapshot, "fr");
            var restored = new FarmCollection(root);
            Check(restored.IsOwned("00FFFF") && restored.IsPriority("00FFFF") && restored.IsOwned("000707"), "Unknown mark lost");
            foreach (var key in new[] { "Backup.InvalidText", "Backup.DuplicateField", "Backup.OutsideCatalog", "Backup.CatalogUnavailable", "Mag.SaveTooLarge" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing translation: " + key);
        }));
    }
}
