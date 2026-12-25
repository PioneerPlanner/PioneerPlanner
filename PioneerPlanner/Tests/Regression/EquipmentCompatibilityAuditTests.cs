using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void EquipmentCompatibilityAuditTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var browser = new EncyclopediaBrowser(catalog, false);
        var classes = new[] { "HUmar", "HUnewearl", "HUcast", "HUcaseal", "RAmar", "RAmarl", "RAcast", "RAcaseal", "FOmar", "FOmarl", "FOnewm", "FOnewearl" };
        // Independent description of the three GC bit groups; do not call the
        // production mask decoder or class-limit lookup to construct the oracle.
        int Profession(string name) => name.StartsWith("HU", StringComparison.Ordinal) ? 1 : name.StartsWith("RA", StringComparison.Ordinal) ? 2 : 4;
        int Species(string name) => name.EndsWith("cast", StringComparison.Ordinal) || name.EndsWith("caseal", StringComparison.Ordinal) ? 16 : name.Contains("new", StringComparison.Ordinal) ? 32 : 8;
        int Sex(string name) => name.EndsWith("earl", StringComparison.Ordinal) || name.EndsWith("marl", StringComparison.Ordinal) || name.EndsWith("caseal", StringComparison.Ordinal) ? 128 : 64;
        bool MaskAllows(int flags, string name) => (flags & Profession(name)) != 0 && (flags & Species(name)) != 0 && (flags & Sex(name)) != 0;
        int? Raw(JsonElement p, string key, int max)
        {
            return p.ValueKind == JsonValueKind.Object && p.TryGetProperty(key, out var value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int n) && n >= 0 && n <= max ? n : null;
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var caps = doc.RootElement.GetProperty("classes").EnumerateArray().ToDictionary(
            c => c.GetProperty("class").GetString()!, c => c.GetProperty("maxStatsDisplay"));
        EligibilityState Expected(ItemRow row, string name)
        {
            var p = row.Item.Parameters;
            if (row.Item.Placeholder || Raw(p, "UsabilityFlags", 255) is not int flags) return EligibilityState.Unknown;
            if (!MaskAllows(flags, name)) return EligibilityState.Unmet;
            if (row.Section != ItemSection.Weapon) return EligibilityState.Met;
            bool missing = false;
            foreach (string stat in new[] { "ATP", "ATA", "MST" })
            {
                int? need = Raw(p, stat + "Required", 65534);
                if (need == 0) continue;
                int? cap = caps.TryGetValue(name, out var limit) ? Raw(limit, stat, 65535) : null;
                if (!need.HasValue || !cap.HasValue) missing = true;
                else if (need.Value > cap.Value) return EligibilityState.Unmet;
            }
            return missing ? EligibilityState.Unknown : EligibilityState.Met;
        }
        Run("Equipment compatibility audit: all 256 masks and invalid inputs", () =>
        {
            Check(GameConstants.Classes.SequenceEqual(classes), "Class order changed");
            for (int mask = 0; mask <= 255; mask++)
                foreach (string name in classes)
                    Check(EquipmentClasses.Allowed(mask, name) == MaskAllows(mask, name), $"Mask {mask:X2}/{name}");
            foreach (int? invalid in new int?[] { null, -1, 256, 65535 })
                foreach (string name in classes)
                    Check(EquipmentClasses.Allowed(invalid, name) == null, "Invalid mask treated as known");
            Check(EquipmentClasses.Allowed(255, "invalid-class") == null, "Unknown class treated as compatible");
        });
        Run("Equipment compatibility audit: raw requirements and 5892 visible class states", () =>
        {
            var rows = browser.Search(null, ItemSection.All).Where(EquipmentEligibility.Supports).ToArray();
            Check(rows.Length == 491, "Visible equipment count");
            var totals = new Dictionary<ItemSection, int>();
            foreach (var row in rows)
            {
                var p = row.Item.Parameters;
                if (row.Weapon is { } w)
                {
                    Check(w.NeedAtp == Raw(p, "ATPRequired", 65534) && w.NeedAta == Raw(p, "ATARequired", 65534) &&
                        w.NeedMst == Raw(p, "MSTRequired", 65534), "Weapon threshold " + row.Id);
                }
                else if (DefensiveFilter.Data(row) is { } d)
                    Check(d.RequiredLevel == Raw(p, "RequiredLevel", 199) + 1, "Defensive level " + row.Id);
                foreach (string name in classes)
                {
                    var state = Expected(row, name);
                    Check(EquipmentEligibility.ClassState(row, name) == state, "Raw state " + row.Id + "/" + name);
                    if (state == EligibilityState.Met) totals[row.Section] = totals.GetValueOrDefault(row.Section) + 1;
                }
            }
            Check(totals.GetValueOrDefault(ItemSection.Weapon) == 2014 && totals.GetValueOrDefault(ItemSection.Armor) == 483 &&
                totals.GetValueOrDefault(ItemSection.Shield) == 1444, "Compatibility baseline changed");
            var angry = rows.Single(r => r.Id == "000F01");
            Check(angry.Weapon!.NeedAtp == 610 && EquipmentEligibility.ClassState(angry, "FOnewearl") == EligibilityState.Unmet,
                "Class ATP cap must still apply");
        });
        Run("Equipment compatibility audit: bilingual class filters agree with grid", () =>
        {
            foreach (bool french in new[] { false, true })
            {
                var b = new EncyclopediaBrowser(catalog, french);
                foreach (var section in new[] { ItemSection.Weapon, ItemSection.Armor, ItemSection.Shield })
                {
                    var rows = b.Search(null, section);
                    foreach (string name in classes)
                    {
                        var expected = rows.Where(r => Expected(r, name) == EligibilityState.Met).Select(r => r.Id).OrderBy(id => id, StringComparer.Ordinal);
                        var actual = (section == ItemSection.Weapon
                            ? b.Search(null, section, filter: new WeaponFilter(Class: name))
                            : b.Search(null, section, defense: new DefensiveFilter(Class: name)))
                            .Select(r => r.Id).OrderBy(id => id, StringComparer.Ordinal);
                        Check(actual.SequenceEqual(expected), $"Class filter {section}/{name}/{french}");
                    }
                }
                Check(b.Search(null, ItemSection.All).Length == 793, "Catalog scope changed");
            }
        });
    }
}
