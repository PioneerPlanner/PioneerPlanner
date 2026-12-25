using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void CharacterWriteSafetyTests()
    {
        void WithProfile(Action<string, string, CharacterService, CharacterService> test)
        {
            var root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-write-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var folder = Path.Combine(root, "Saves");
                var a = new CharacterService(folder);
                var b = new CharacterService(folder);
                a.AddCharacter(new Character { Name = "Synthetic", ClassName = "RAmar", Level = 124 });
                test(root, Path.Combine(folder, "characters.json"), a, b);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
        void Unchanged(string path, Action action)
        {
            var before = File.ReadAllBytes(path);
            Throws<InvalidOperationException>(action);
            Check(before.SequenceEqual(File.ReadAllBytes(path)), "Conflict changed the saved bytes");
        }
        Character Clone(Character c) => JsonSerializer.Deserialize<Character>(JsonSerializer.Serialize(c))!;

        Run("Character writes: stale update, clone, whole roster and delete cannot overwrite newer data", () =>
            WithProfile((root, path, a, b) =>
            {
                var staleList = b.LoadCharacters();
                var stale = staleList.Single();
                var edit = Clone(stale);
                var current = a.LoadCharacters().Single();
                current.Level = 125;
                a.UpdateCharacter(current);
                stale.MagPow = 120;
                edit.Name = "Edited";
                Unchanged(path, () => b.UpdateCharacter(stale));
                Unchanged(path, () => b.UpdateCharacter(stale, edit));
                Unchanged(path, () => b.SaveCharacters(staleList));
                Unchanged(path, () => b.DeleteCharacter(stale));
                var fresh = b.LoadCharacters().Single();
                Check(fresh.Level == 125 && fresh.MagPow == 0, "Newer progress lost");
                var replacement = Clone(fresh);
                replacement.Name = "Fresh edit";
                b.UpdateCharacter(fresh, replacement);
                Check(a.LoadCharacters().Single().Name == "Fresh edit", "Fresh clone refused");
            }));

        Run("Character writes: independent additions, deleted targets and untracked copies", () =>
            WithProfile((root, path, a, b) =>
            {
                var old = a.LoadCharacters().Single();
                b.AddCharacter(new Character { Name = "Second" });
                a.AddCharacter(new Character { Name = "Third" });
                Check(a.LoadCharacters().Count == 3, "Independent add lost a character");
                var fresh = b.LoadCharacters().Single(x => x.Id == old.Id);
                b.DeleteCharacter(fresh);
                Unchanged(path, () => a.UpdateCharacter(old));
                Unchanged(path, () => a.AddCharacter(a.LoadCharacters().First()));
                var untracked = Clone(a.LoadCharacters().First());
                Unchanged(path, () => a.UpdateCharacter(untracked));
                Check(a.LoadCharacters().Count == 2, "Deleted record resurrected");
                Check(!Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*.tmp").Any(), "Temporary file leaked");
            }));

        Run("Character writes: cached material and gear drafts preserve independent changes", () =>
            WithProfile((root, path, a, b) =>
            {
                var displayed = a.LoadCharacters().Single();
                var changed = b.LoadCharacters().Single();
                changed.TargetBuild = "new-goal";
                changed.MagPow = 120;
                b.UpdateCharacter(changed);
                var stored = a.LoadCharacters().Single();
                Throws<InvalidOperationException>(() => CharacterService.RequireSheetFields(displayed, stored, gear: true));
                CharacterService.RequireSheetFields(displayed, stored, gear: false);
                stored.PowerMaterials = 12;
                a.UpdateCharacter(stored);
                var saved = b.LoadCharacters().Single();
                Check(saved.MagPow == 120 && saved.PowerMaterials == 12 && saved.TargetBuild == "new-goal", "Independent changes lost");
                Throws<InvalidOperationException>(() => CharacterService.RequireSheetFields(displayed, saved, gear: false));
                displayed.PowerMaterials = 12;
                displayed.MagPow = 120;
                CharacterService.RequireSheetFields(displayed, saved, gear: true);
                saved.Level++;
                Throws<InvalidOperationException>(() => CharacterService.RequireSheetFields(displayed, saved, gear: false));
            }));

        Run("Character writes: profile lock excludes competing operations and restore invalidates earlier reads", () =>
            WithProfile((root, path, a, b) =>
            {
                var snap = LocalBackupService.Capture(root, "en");
                var before = File.ReadAllBytes(path);
                using (ProfileWriteLock.Acquire(Path.GetDirectoryName(path)!))
                {
                    Throws<IOException>(() => b.AddCharacter(new Character { Name = "Blocked" }));
                    Throws<IOException>(() => LocalBackupService.Restore(root, snap, "en"));
                    Check(before.SequenceEqual(File.ReadAllBytes(path)), "Locked write changed data");
                }
                using (ProfileWriteLock.Acquire(root, "instance.lock"))
                    Throws<IOException>(() => ProfileWriteLock.Acquire(root, "instance.lock").Dispose());
                using (ProfileWriteLock.Acquire(root, "instance.lock")) { }
                var updated = a.LoadCharacters().Single(); updated.Level = 126; a.UpdateCharacter(updated);
                var stale = b.LoadCharacters().Single();
                var recovery = LocalBackupService.Restore(root, snap, "en");
                Check(File.Exists(recovery), "Restore missing recovery");
                Unchanged(path, () => b.UpdateCharacter(stale));
                Check(a.LoadCharacters().Single().Level == 124, "Restore did not restore expected roster");
                foreach (var key in new[] {"Save.Conflict", "Save.WriteBusy", "Save.InstanceBusy", "Save.InstanceUnavailable"})
                    Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing conflict translation");
            }));
    }
}
