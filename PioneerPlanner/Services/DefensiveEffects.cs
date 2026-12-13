using System;
using System.Collections.Generic;
using System.Text.Json;
using static PioneerPlanner.Services.EquipmentTables;

namespace PioneerPlanner.Services;

// Read-only facts from the local GC tables. Special effects and sets are
// descriptive, never applied to character or optimizer statistics.
internal sealed class DefensiveEffects
{
    internal List<(string Stat, int Amount)> Bonuses { get; } = new();
    internal List<(int Tech, int Percent, bool Range)> Techniques { get; } = new();
    internal bool Partial { get; private set; }
    internal bool IsMerge { get; }
    internal string? EffectKey { get; }
    internal string[] SetCodes { get; } = Array.Empty<string>();
    internal bool DoubleSet { get; }
    internal DefensiveEffects(EncyclopediaItem item, EquipmentTables tables)
    {
        if (item.Placeholder || item.Category is not ("armor" or "shield")) return;
        string id = item.Id;
        IsMerge = string.CompareOrdinal(id, "01023A") >= 0 && string.CompareOrdinal(id, "010249") <= 0;
        var b = tables.Boost(Number(item.Parameters, "StatBoostEntryIndex"));
        int? stat = Number(b, "Stat1"), amount = Number(b, "Amount1");
        // Only primary stat codes actually reviewed for defensive gear. Grouped
        // codes (Red Ring) and second slots must not be interpreted by analogy.
        if (stat is int s && amount is int n)
        {
            string? label = s switch { 1 => "ATP", 2 => "ATA", 10 => "ATA", _ => null };
            if (label != null && n > 0) Bonuses.Add((label, s == 10 ? -n : n));
            else if (s != 0 || n != 0) Partial = true;
        }
        else Partial = true;
        if (Number(b, "Stat2") != 0 || Number(b, "Amount2") != 0) Partial = true;
        if (id == "01021B") Partial = true; // Force Wall table does not encode the advertised MST bonus.
        var t = tables.TechBoost(Number(item.Parameters, "TechBoostEntryIndex"));
        for (int i = 1; i <= 3; i++)
        {
            var tech = Number(t, "TechNum" + i);
            var flags = Number(t, "Flags" + i);
            var value = Field(t, "Amount" + i);
            if (tech == 255 && flags == 0 && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var zero) && zero == 0) continue;
            if (tech is not int k || value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out double a)
                || !double.IsFinite(a) || a <= 0 || a > 1 || Math.Abs(a * 100 - Math.Round(a * 100)) >= .001)
            { Partial = true; continue; }
            // In these local GC tables, Merge support slots use flag 0. Do not equate this with a
            // damage bonus; Megid and other flag-1 effects are outside this scope.
            if (flags == 0 && k is >= 0 and <= 8) Techniques.Add((k, (int)Math.Round(a * 100), false));
            else if (flags == 0 && (k is 10 or 13 or 15 or 16)) Techniques.Add((k, (int)Math.Round(a * 100), true));
            else Partial = true;
        }
        EffectKey = id switch
        {
            "01011B" => "HpRegen", "01011C" => "TpRegen",
            "010120" or "010121" or "010122" or "01012B" => "HpDrain",
            "010123" => "Traps", "01012D" => "Love", "010131" => "TpDrain",
            "010133" => "Paralysis", "010216" => "Poison", "010221" => "Proto",
            "010222" => "BlockHp", "010223" => "BlockHpTp",
            "01011F" => "SecondBonus", "01021B" => "ForceWall", "010227" => "RedRing",
            _ => null
        };
        SetCodes = id switch
        {
            "010126" or "010224" => new[] { "000205", "010126", "010224" },
            "010127" or "010225" => new[] { "000606", "010127", "010225" },
            "010128" or "010226" => new[] { "000105", "010128", "010226" },
            "01021A" => new[] { "001A00", "01021A" },
            _ => Array.Empty<string>()
        };
        DoubleSet = id == "01021A";
    }
}
