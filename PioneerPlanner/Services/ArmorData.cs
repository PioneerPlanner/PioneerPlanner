using System;
using static PioneerPlanner.Services.EquipmentTables;

namespace PioneerPlanner.Services;

// Read-only defensive equipment projection. No player equipment or drop-rate changes.
internal enum ArmorAccess { Standard, Referenced, Unknown }

internal abstract class DefensiveEquipmentData
{
    internal string Id { get; }
    internal DefensiveEffects Effects { get; }
    internal int? Stars { get; }
    internal int? MinDfp { get; }
    internal int? MaxDfp { get; }
    internal int? MinEvp { get; }
    internal int? MaxEvp { get; }
    internal int? RequiredLevel { get; }
    internal int? Flags { get; }
    internal int? Efr { get; }
    internal int? Eic { get; }
    internal int? Eth { get; }
    internal int? Edk { get; }
    internal int? Elt { get; }
    // These models are documented as combinations, not randomly generated drops.
    internal bool InheritsDefenseBonuses => Effects.IsMerge || Id == "01022A";
    internal bool CombinationWithoutBonus => Id is "010120" or "010121" or "010122" or "01012D" or "01012F";
    internal bool HasNonDropDefense => InheritsDefenseBonuses || CombinationWithoutBonus;
    internal bool HistoricalOnlineOnly => Id is "010118" or "010119" or "01011A" or "010120" or "010121" or "010122" or "01012C" or "01012D" or "01012F" or "01022A";

    protected DefensiveEquipmentData(EncyclopediaItem item, EquipmentTables tables, string category)
    {
        Id = item.Id;
        Effects = new DefensiveEffects(item, tables);
        if (item.Category != category || item.Placeholder) return;
        var p = item.Parameters;
        // A valid item ID is needed for the companion star lookup.
        if (Number(p, "ID") == item.TextId) Stars = tables.Stars(item.TextId);
        MinDfp = Number(p, "DFP", 65534);
        MaxDfp = DropUpperBound(MinDfp, Number(p, "DFPRange", 255));
        MinEvp = Number(p, "EVP", 65534);
        MaxEvp = DropUpperBound(MinEvp, Number(p, "EVPRange", 255));
        // GC level in the parameter table is zero-based (e.g. Guard Wave 100 -> 101).
        RequiredLevel = Number(p, "RequiredLevel", 199) + 1;
        Flags = Number(p, "UsabilityFlags", 255);
        Efr = Number(p, "EFR", 255);
        Eic = Number(p, "EIC", 255);
        Eth = Number(p, "ETH", 255);
        Edk = Number(p, "EDK", 255);
        Elt = Number(p, "ELT", 255);

    }

    // Range is a count/exclusive upper bound in the GC random generation reference.
    // Zero means fixed. Do not infer the result for all quests, shops or combinations.
    internal static int? DropUpperBound(int? basis, int? range) =>
        basis is int b && range is int r && b >= 0 && b <= 65534 && r is >= 0 and <= 255
            && b + Math.Max(0, r - 1) <= 65534 ? b + Math.Max(0, r - 1) : null;

    internal bool? CanEquip(string name) => EquipmentClasses.Allowed(Flags, name);
}

internal sealed class ArmorData : DefensiveEquipmentData
{
    internal ArmorAccess Access { get; }

    internal ArmorData(EncyclopediaItem item, EquipmentTables tables) : base(item, tables, "armor")
    {
        Access = ArmorAccess.Unknown;
        if (item.Category != "armor" || item.Placeholder) return;
        // Only reference classifications established for this milestone. Unknowns stay visible.
        if (Id.Length == 6 && Id.StartsWith("0101", StringComparison.Ordinal) &&
            byte.TryParse(Id.AsSpan(4), System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out byte model) && model <= 0x17)
            Access = ArmorAccess.Standard;
        else if (Id.Length == 6 && Id.StartsWith("0101", StringComparison.Ordinal) &&
            byte.TryParse(Id.AsSpan(4), System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out byte rare) && rare is >= 0x18 and <= 0x34)
            Access = ArmorAccess.Referenced; // GC Plus armor index, including historical online rewards.
    }
}
