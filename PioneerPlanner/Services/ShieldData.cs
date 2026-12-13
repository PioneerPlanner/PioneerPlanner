using System;
using System.Globalization;

namespace PioneerPlanner.Services;

internal enum ShieldAccess { Standard, Referenced, Unknown, Variant, NoOfficialRoute }

internal sealed class ShieldData : DefensiveEquipmentData
{
    internal ShieldAccess Access { get; }

    internal ShieldData(EncyclopediaItem item, EquipmentTables tables) : base(item, tables, "shield")
    {
        Access = ShieldAccess.Unknown;
        if (item.Category != "shield" || item.Placeholder) return;
        if (Id.Length != 6 || !Id.StartsWith("0102", StringComparison.Ordinal) ||
            !byte.TryParse(Id.AsSpan(4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte model)) return;
        if (model <= 0x14) Access = ShieldAccess.Standard;
        // These specific models are named in the GC Plus reference. This does not
        // establish availability in every edition, region or game mode.
        else if (model is 0x15 or 0x16 or 0x18 or 0x1A or 0x1E or 0x1F or 0x20 or
            0x22 or 0x24 or 0x26 or 0x28 or 0x29 or 0x2A or 0x2B or 0x35 or
            >= 0x3A and <= 0x4E or 0x50 or 0x51 or 0x52)
            Access = ShieldAccess.Referenced;
        else if (model == 0x27) Access = ShieldAccess.NoOfficialRoute;
        // The extra Barrier entries and the eight codes per coloured ring remain
        // distinct until their encoding and acquisition have been audited.
        else if (model is 0x34 or >= 0x36 and <= 0x39 or >= 0x53 and <= 0x82)
            Access = ShieldAccess.Variant;
    }
}
