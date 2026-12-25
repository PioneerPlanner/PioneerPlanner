using System;
using System.IO;
using System.Linq;
using System.Text;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void ExportAndIdentitySafetyTests()
    {
        void WithTemp(Action<string> test)
        {
            string root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-export-audit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try { test(root); }
            finally { Directory.Delete(root, true); }
        }
        Run("Exports: atomic replacement, encoding, protected paths and failed write preserve bytes", () => WithTemp(root =>
        {
            string profile = Path.Combine(root, "Profile");
            Directory.CreateDirectory(profile);
            string managed = Path.Combine(profile, "language.txt");
            File.WriteAllText(managed, "fr");
            Throws<InvalidDataException>(() => SafeUserExport.Write(managed, "en", profileRoot: profile));
            Throws<InvalidDataException>(() => SafeUserExport.Write(Path.Combine(profile, "..", "Profile", "language.txt"), "en", profileRoot: profile));
            Check(File.ReadAllText(managed) == "fr", "Managed file overwritten");
            string target = Path.Combine(root, "Profile-export.txt");
            SafeUserExport.Write(target, "ancien", profileRoot: profile);
            byte[] original = File.ReadAllBytes(target);
            Throws<EncoderFallbackException>(() => SafeUserExport.Write(target, "\uD800", new UTF8Encoding(false, true), profile));
            Check(File.ReadAllBytes(target).SequenceEqual(original), "Failed export destroyed old file");
            Check(!Directory.EnumerateFiles(root, "*.tmp").Any(), "Temporary file leaked");
            SafeUserExport.Write(target, "évolution", new UTF8Encoding(true), profile);
            Check(File.ReadAllText(target) == "évolution" && File.ReadAllBytes(target).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }), "BOM or text lost");
            SafeUserExport.Write(target, "new", profileRoot: profile);
            Check(File.ReadAllBytes(target).SequenceEqual(Encoding.UTF8.GetBytes("new")), "Default encoding changed");
        }));
        Run("Character identity: incompatible class edits leave stored materials intact", () => WithTemp(root =>
        {
            var service = new CharacterService(root);
            service.AddCharacter(new Character { Name = "Test", ClassName = "HUmar", PowerMaterials = 151, MindMaterials = 1, TpMaterials = 1 });
            string path = Path.Combine(root, "characters.json");
            byte[] original = File.ReadAllBytes(path);
            var candidate = service.LoadCharacters().Single(); candidate.ClassName = "HUcast";
            Throws<InvalidOperationException>(() => service.UpdateCharacter(candidate));
            Check(File.ReadAllBytes(path).SequenceEqual(original), "Rejected android edit was written");
            var list = service.LoadCharacters(); list[0].ClassName = "HUnewearl";
            Throws<InvalidOperationException>(() => service.SaveCharacters(list));
            Check(File.ReadAllBytes(path).SequenceEqual(original), "Rejected budget edit was written");
            candidate = service.LoadCharacters().Single(); candidate.PowerMaterials = 150; candidate.MindMaterials = 0; candidate.TpMaterials = 0;
            service.UpdateCharacter(candidate);
            candidate.ClassName = "HUcast"; service.UpdateCharacter(candidate);
            Check(service.LoadCharacters().Single().ClassName == "HUcast", "Compatible class edit refused");
        }));
        Run("Character identity: attached goal is never silently removed by class or section change", () => WithTemp(root =>
        {
            var service = new CharacterService(root);
            service.AddCharacter(new Character { Name = "Goal", TargetBuild = "opaque-legacy-goal" });
            string path = Path.Combine(root, "characters.json");
            byte[] original = File.ReadAllBytes(path);
            var candidate = service.LoadCharacters().Single(); candidate.SectionId = "Yellowboze";
            Throws<InvalidOperationException>(() => service.UpdateCharacter(candidate));
            candidate = service.LoadCharacters().Single(); candidate.ClassName = "RAmar"; candidate.TargetBuild = null;
            Throws<InvalidOperationException>(() => service.UpdateCharacter(candidate));
            Check(File.ReadAllBytes(path).SequenceEqual(original), "Goal lost on rejected change");
            candidate = service.LoadCharacters().Single(); candidate.Level = 2; service.UpdateCharacter(candidate);
            Check(service.LoadCharacters().Single().TargetBuild == "opaque-legacy-goal", "Ordinary progress lost goal");
            candidate.TargetBuild = null; service.UpdateCharacter(candidate);
            candidate.ClassName = "RAmar"; service.UpdateCharacter(candidate);
            Check(service.LoadCharacters().Single().ClassName == "RAmar", "Explicit removal did not allow change");
            foreach (string key in new[] { "Export.ProtectedPath", "Export.UnsafePath", "Character.ChangeBudget", "Character.ChangeGoal" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing translation");
        }));
    }
}
