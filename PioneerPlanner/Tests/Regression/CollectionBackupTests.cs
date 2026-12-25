using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void CollectionBackupTests()
    {
        const string frozen = "004500", justy = "000707", lavis = "001F00";
        void WithBackup(Action<string> test)
        {
            var root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-collection-backup-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                new CharacterService(Path.Combine(root, "Saves")).AddCharacter(new Character { Name = "Backup witness", Level = 124 });
                File.WriteAllText(Path.Combine(root, "language.txt"), "fr");
                test(root);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
        Run("Collection backup: owned and priority round-trip, recovery and legacy preservation", () => WithBackup(root =>
        {
            var original = new FarmCollection(root);
            original.SetOwned(frozen, true); original.SetPriority(frozen, true); original.SetPriority(justy, true);
            var snapshot = LocalBackupService.Capture(root, "fr");
            Check(snapshot.SchemaVersion == 2 && FarmCollection.ValidateBackup(snapshot.CollectionJson!) == (1, 2), "Collection missing from backup");
            var path = Path.Combine(root, "collection.ppbackup");
            LocalBackupService.Write(path, snapshot);
            Check(LocalBackupService.Read(path) == snapshot, "Backup file lost collection");
            original.SetOwned(frozen, false); original.SetPriority(justy, false); original.SetPriority(lavis, true);
            var changed = LocalBackupService.Capture(root, "en");
            string recovery = LocalBackupService.Restore(root, LocalBackupService.Read(path), "en");
            Check(LocalBackupService.Read(recovery) == changed && LocalBackupService.Capture(root, "fr") == snapshot, "Full restoration or recovery failed");
            var restored = new FarmCollection(root);
            Check(restored.IsOwned(frozen) && restored.IsPriority(frozen) && restored.IsPriority(justy) && !restored.IsPriority(lavis), "Restored marks differ");
            Throws<InvalidOperationException>(() => original.SetOwned(justy, true));
            var bytes = File.ReadAllBytes(FarmCollection.SavePath(root));
            var legacyPath = Path.Combine(root, "legacy.ppbackup");
            File.WriteAllText(legacyPath, JsonSerializer.Serialize(new { SchemaVersion = 1, CharactersJson = "[]", Language = "en" }));
            var legacy = LocalBackupService.Read(legacyPath);
            var legacyRecovery = LocalBackupService.Restore(root, legacy, "fr");
            Check(legacy.CollectionJson == null && bytes.SequenceEqual(File.ReadAllBytes(FarmCollection.SavePath(root))) &&
                LocalBackupService.Read(legacyRecovery) == snapshot, "Legacy backup erased collection or recovery");
            Check(new CharacterService(Path.Combine(root, "Saves")).LoadCharacters().Count == 0 && File.ReadAllText(Path.Combine(root, "language.txt")) == "en", "Legacy restore failed");
        }));
        Run("Collection backup: invalid imports, locks, quarantine and rollback of all files", () => WithBackup(root =>
        {
            var collection = new FarmCollection(root);
            collection.SetOwned(frozen, true); collection.SetPriority(justy, true);
            var snap = LocalBackupService.Capture(root, "fr");
            string path = FarmCollection.SavePath(root), roster = Path.Combine(root, "Saves", "characters.json"), lang = Path.Combine(root, "language.txt");
            var before = File.ReadAllBytes(path); var rosterBefore = File.ReadAllBytes(roster);
            foreach (var invalid in new[] { snap with { CollectionJson = null }, snap with { SchemaVersion = 1 },
                snap with { CollectionJson = "null" }, snap with { CollectionJson = "{\"Version\":2,\"Owned\":[\"004500\",\"004500\"],\"Priorities\":[]}" } })
            {
                Throws<InvalidDataException>(() => LocalBackupService.Restore(root, invalid, "fr"));
                Check(before.SequenceEqual(File.ReadAllBytes(path)) && rosterBefore.SequenceEqual(File.ReadAllBytes(roster)), "Invalid import changed data");
            }
            using (ProfileWriteLock.Acquire(Path.GetDirectoryName(path)!, "collection.write.lock"))
            {
                Throws<IOException>(() => LocalBackupService.Capture(root, "fr"));
                Throws<IOException>(() => LocalBackupService.Restore(root, snap, "fr"));
            }
            var broken = new byte[] { 0x7B, 0xFF };
            File.WriteAllBytes(path, broken);
            Throws<OperationCanceledException>(() => LocalBackupService.Restore(root, snap, "fr", _ => false));
            Check(broken.SequenceEqual(File.ReadAllBytes(path)), "Refusal altered collection");
            string recovery = LocalBackupService.Restore(root, snap, "fr", _ => true);
            Check(broken.SequenceEqual(File.ReadAllBytes(Path.Combine(recovery, "collection-v1.json"))) &&
                before.SequenceEqual(File.ReadAllBytes(path)), "Quarantine did not preserve original collection");
            // Fail on the language write after the roster AND collection have been replaced.
            File.Delete(lang); Directory.CreateDirectory(lang);
            var replacement = snap with { CharactersJson = "[]", CollectionJson = FarmCollection.EmptyJson, Language = "en" };
            Throws<IOException>(() => LocalBackupService.Restore(root, replacement, "fr"));
            Check(before.SequenceEqual(File.ReadAllBytes(path)) && rosterBefore.SequenceEqual(File.ReadAllBytes(roster)), "Rollback lost roster or collection");
            File.Delete(path);
            Throws<IOException>(() => LocalBackupService.Restore(root, snap, "fr"));
            Check(!File.Exists(path) && rosterBefore.SequenceEqual(File.ReadAllBytes(roster)), "Rollback did not restore absence of collection");
        }));
    }
}
