using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void CharacterSaveValidationTests()
    {
        void WithRoster(Action<string, string, CharacterService> test)
        {
            var root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-validation-" + Guid.NewGuid().ToString("N"));
            try
            {
                var folder = Path.Combine(root, "Saves");
                var service = new CharacterService(folder);
                test(root, Path.Combine(folder, "characters.json"), service);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
        Run("Character validation: malformed roots and missing or duplicate identities are never overwritten", () =>
            WithRoster((root, path, service) =>
            {
                Check(service.LoadCharacters().Count == 0, "Absent roster not empty");
                var id = Guid.NewGuid();
                string record = JsonSerializer.Serialize(new Character { Id = id, Name = "Synthetic" });
                foreach (string invalid in new[] { "null", "[", "{}", "[null]", "[{\"Name\":\"A\"}]", "[{\"Id\":\"00000000-0000-0000-0000-000000000000\"}]", $"[{record},{record}]", $"[{{\"Id\":\"{id}\",\"Id\":\"{id}\"}}]" })
                {
                    File.WriteAllText(path, invalid);
                    var original = File.ReadAllBytes(path);
                    Throws<InvalidDataException>(() => service.LoadCharacters());
                    Throws<InvalidDataException>(() => service.AddCharacter(new Character { Name = "Must not write" }));
                    Throws<InvalidDataException>(() => LocalBackupService.Capture(root, "fr"));
                    Check(original.SequenceEqual(File.ReadAllBytes(path)), "Invalid roster was changed");
                }
                File.WriteAllText(path, $"[{{\"Id\":\"{id}\",\"Name\":\"Legacy\"}}]");
                var legacy = service.LoadCharacters().Single();
                Check(legacy.Id == id && legacy.Level == 1 && legacy.UnitIds.Length == 4, "Legacy defaults lost");
                legacy.Level = 2; service.UpdateCharacter(legacy);
                Check(service.LoadCharacters().Single().Level == 2, "Valid legacy edit refused");
            }));
        Run("Character validation: numeric bounds and slot limits before import or commit", () =>
            WithRoster((root, path, service) =>
            {
                service.AddCharacter(new Character { Name = "Safe" });
                var original = File.ReadAllBytes(path);
                foreach (Action<Character> change in new Action<Character>[] {
                    c => { c.PowerMaterials = int.MaxValue; c.DefenseMaterials = 1; },
                    c => c.HpMaterials = 126, c => c.TpMaterials = -1,
                    c => { c.MagPow = 200; c.MagDef = 5; }, c => c.MagMind = -1,
                    c => c.UnitIds = new string[5], c => c.Level = 201, c => c.SectionId = "Invalid" })
                {
                    var candidate = service.LoadCharacters().Single(); change(candidate);
                    var snapshot = new LocalBackupService.Snapshot(1, JsonSerializer.Serialize(new[] { candidate }), "fr");
                    Throws<InvalidDataException>(() => LocalBackupService.Validate(snapshot));
                    Throws<InvalidDataException>(() => LocalBackupService.Restore(root, snapshot, "fr"));
                    Throws<InvalidDataException>(() => service.UpdateCharacter(candidate));
                    Check(original.SequenceEqual(File.ReadAllBytes(path)), "Invalid candidate modified roster");
                }
                var valid = service.LoadCharacters().Single(); valid.MagPow = 195; valid.MagDef = 5; valid.PowerMaterials = 250;
                service.UpdateCharacter(valid);
                Check(service.LoadCharacters().Single().PowerMaterials == 250, "Valid boundary rejected");
            }));
        Run("Local backup: explicit quarantine, exact bytes and rollback on second write failure", () =>
            WithRoster((root, path, service) =>
            {
                service.AddCharacter(new Character { Name = "Restore me", Level = 125 });
                var snapshot = LocalBackupService.Capture(root, "fr");
                string lang = Path.Combine(root, "language.txt");
                byte[] broken = { 0xEF, 0xBB, 0xBF, 0x5B, 0xFF };
                byte[] oldLang = { 0xEF, 0xBB, 0xBF, 0x65, 0x6E };
                File.WriteAllBytes(path, broken); File.WriteAllBytes(lang, oldLang);
                Throws<OperationCanceledException>(() => LocalBackupService.Restore(root, snapshot, "en"));
                Throws<OperationCanceledException>(() => LocalBackupService.Restore(root, snapshot, "en", _ => false));
                Check(broken.SequenceEqual(File.ReadAllBytes(path)) && oldLang.SequenceEqual(File.ReadAllBytes(lang)), "Refusal altered original");
                string? proposed = null;
                var recovery = LocalBackupService.Restore(root, snapshot, "en", p => { proposed = p; return true; });
                Check(recovery == proposed && broken.SequenceEqual(File.ReadAllBytes(Path.Combine(recovery, "characters.json"))) &&
                    oldLang.SequenceEqual(File.ReadAllBytes(Path.Combine(recovery, "language.txt"))), "Quarantine did not preserve bytes");
                Check(service.LoadCharacters().Single().Level == 125 && File.ReadAllText(lang) == "fr", "Restore failed");
                File.WriteAllBytes(path, broken); File.Delete(lang); Directory.CreateDirectory(lang);
                Throws<IOException>(() => LocalBackupService.Restore(root, snapshot, "en", _ => true));
                Check(broken.SequenceEqual(File.ReadAllBytes(path)), "Second-write failure did not restore original bytes");
                foreach (var key in new[] { "Save.InvalidRoster", "Backup.QuarantineConfirm" })
                    Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing translation");
            }));
    }
}
