using System;
using System.Collections.Generic;
using System.Linq;

namespace PioneerPlanner.Services;

// Read-only encyclopedia interpretation. Do not feed this into the optimizer:
// saved builds use their existing baseline unit calculation.
internal sealed class UnitData
{
    private static readonly string[] Direct = { "ATP", "MST", "ATA", "EVP", "HP", "TP", "DFP", "LCK" };
    private static readonly string[] Resists = { "EFR", "EIC", "ETH", "ELT", "EDK" };
    internal string Id { get; }
    internal int? Stat { get; }
    internal int? Amount { get; }
    internal int? Modifier { get; }
    internal int? Stars { get; }
    // All 72 base models (00–47) are listed in the GameCube Plus index.
    // This status refers to the model, not to variant drops or exact effect timing.
    internal bool Documented { get; }
    private static bool IsDocumentedModel(EncyclopediaItem item) =>
        !item.Placeholder && item.Category == "unit" && item.Id.Length == 6 &&
        item.Id.StartsWith("0103", StringComparison.Ordinal) &&
        int.TryParse(item.Id.AsSpan(4), System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out int index) &&
        index >= 0 && index < 0x48 && item.TextId == 0x2AF + index;
    internal string Family => Stat switch
    {
        >= 0 and <= 8 => "Stats", >= 9 and <= 14 => "Resistance",
        15 or 16 or 17 => "Recovery", 18 => "Technique", 19 => "Battle",
        >= 22 and <= 27 => "Cure", _ => "Unknown"
    };
    internal UnitData(EncyclopediaItem item, EquipmentTables tables)
    {
        Id = item.Id;
        Documented = IsDocumentedModel(item);
        Stat = EquipmentTables.Number(item.Parameters, "Stat", 255);
        Amount = EquipmentTables.Number(item.Parameters, "StatAmount");
        Modifier = EquipmentTables.Number(item.Parameters, "ModifierAmount");
        Stars = EquipmentTables.Number(item.Parameters, "ID") == item.TextId ? tables.Stars(item.TextId) : null;
    }
    internal IReadOnlyList<(string Stat, decimal Amount)> Bonuses()
    {
        if (Amount is not int amount || Stat is not int stat) return Array.Empty<(string, decimal)>();
        if (stat is >= 0 and <= 7) return new[] { (Direct[stat], (decimal)amount) };
        if (stat == 8) return new[] { ("ATP", (decimal)amount), ("DFP", (decimal)amount),
            ("MST", (decimal)amount), ("EVP", (decimal)amount), ("LCK", (decimal)amount), ("ATA", amount / 10m) };
        if (stat is >= 9 and <= 13) return new[] { (Resists[stat - 9], (decimal)amount) };
        if (stat == 14) return Resists.Select(r => (r, (decimal)amount)).ToArray();
        return Array.Empty<(string, decimal)>();
    }
    // Historical GC guides describe these percentages; not a direct mapping
    // of StatAmount and not a measured animation / DPS multiplier.
    internal int? HistoricalBattlePercent => Stat == 19 && Amount.HasValue ? Id switch
    {
        "01033F" when Amount == 5 => 10,
        "010340" when Amount == 10 => 20,
        "010341" when Amount == 20 => 30,
        _ => null
    } : null;

    // The local values match known timing interpretations in another edition.
    // Present as an estimate ONLY, not as confirmed GC seconds.
    internal int? IndicativeRecoverySeconds => Stat is >= 15 and <= 17 && Amount is > 0 and <= 60
        ? Amount : null;

    // Common-unit generator reference (newserv ItemCreator.cc, GC_V3): only
    // 00–0F receive modifiers; rare acquisition is NOT implied by this rule.
    // Do not create additional catalogue IDs or change the optimizer.
    internal IReadOnlyList<(string Suffix, int Amount)> VariantBonuses()
    {
        if (Stat is not (>= 0 and <= 3) || Amount is not int amount || Modifier is not int step || step <= 0 ||
            Id.Length != 6 || !Id.StartsWith("0103", StringComparison.Ordinal) ||
            !int.TryParse(Id.AsSpan(4), System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out int index) || index > 15 || amount < 2 * step)
            return Array.Empty<(string, int)>();
        return new[] { ("--", amount - 2 * step), ("-", amount - step), ("+", amount + step), ("++", amount + 2 * step) };
    }

    internal string? EffectKey => Stat switch
    {
        15 => "Hp", 16 => "Tp", 17 => "Pb", 18 => "Technique", 19 => "Battle",
        22 => "Poison", 23 => "Paralysis", 24 => "Shock", 25 => "Slow", 26 => "Confuse", 27 => "Freeze", _ => null
    };
}
