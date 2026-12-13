using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using static PioneerPlanner.Services.EquipmentTables;

namespace PioneerPlanner.Services;

internal enum WeaponAccess { Standard, Referenced, Online, EsBase, EsOption, Unavailable, Technical, Unknown }
internal enum WeaponScope { Normal, AllCodes, Documented, Online, EsOptions, Uncertain, Unavailable, Technical }
internal enum WeaponSort { Name, MaxAtp, MinAtp, Ata, Stars, NeedAtp, NeedAta, NeedMst }
// Numeric values are the GC WeaponKind codes and must stay independent of display order.
internal enum WeaponFamily
{
    Fist = 0, Saber = 1, Sword = 2, Dagger = 3, Partisan = 4, Slicer = 5, Handgun = 6,
    Rifle = 7, Mechgun = 8, Shot = 9, Cane = 10, Rod = 11, Wand = 12, Claw = 13,
    DoubleSaber = 14, TwinSword = 15, Katana = 16, Launcher = 17, Card = 18
}

internal sealed record WeaponFilter(WeaponFamily? Family = null, int? Stars = null, string? Class = null,
    WeaponScope Scope = WeaponScope.Normal, WeaponSort Sort = WeaponSort.Name)
{
    internal bool Matches(WeaponData w, bool exact)
    {
        if ((Family != null && w.Family != Family) || (Stars != null && w.Stars != Stars) ||
            (Class != null && w.CanEquip(Class) != true)) return false;
        return Scope switch
        {
            WeaponScope.Normal => exact || w.Visible,
            WeaponScope.AllCodes => true,
            WeaponScope.Documented => w.Access is WeaponAccess.Standard or WeaponAccess.Referenced or WeaponAccess.Online or WeaponAccess.EsBase,
            WeaponScope.Online => w.Access is WeaponAccess.Online or WeaponAccess.EsBase,
            WeaponScope.EsOptions => w.Access == WeaponAccess.EsOption,
            WeaponScope.Uncertain => w.Access is WeaponAccess.Unknown or WeaponAccess.EsOption,
            WeaponScope.Unavailable => w.Access == WeaponAccess.Unavailable,
            WeaponScope.Technical => w.Access == WeaponAccess.Technical,
            _ => false
        };
    }
}

internal sealed class WeaponData
{
    internal string Id { get; }
    internal WeaponAccess Access { get; }
    internal bool Visible => Access is not (WeaponAccess.EsOption or WeaponAccess.Unavailable or WeaponAccess.Technical);
    internal WeaponFamily? Family { get; }
    internal int? Stars { get; }
    internal int? MinAtp { get; }
    internal int? MaxAtp { get; }
    internal int? Ata { get; }
    internal int? Mst { get; private set; }
    internal int? Grind { get; }
    internal int? NeedAtp { get; }
    internal int? NeedAta { get; }
    internal int? NeedMst { get; }
    internal int? Flags { get; }
    internal int? Special { get; }
    internal bool Reversed { get; }
    internal bool PartialBonus { get; private set; }
    internal List<(string Stat, int Amount)> Bonuses { get; } = new();
    internal List<(int Tech, int Percent, bool Range, bool Pierce)> Techniques { get; } = new();
    private readonly EquipmentTables _tables;

    internal WeaponData(EncyclopediaItem item, EquipmentTables tables)
    {
        Id = item.Id;
        _tables = tables;
        Access = Classify(item);
        if (Access == WeaponAccess.Technical) return; // sentinel values are not stats
        var p = item.Parameters;
        if (Number(p, "WeaponKind", 18) is int kind) Family = (WeaponFamily)kind;
        if (Number(p, "ID") == item.TextId) Stars = tables.Stars(item.TextId);
        MinAtp = Number(p, "ATPMin", 65534);
        MaxAtp = Number(p, "ATPMax", 65534);
        if (MinAtp is int min && MaxAtp is int max && min > max)
        {
            Reversed = true;
            // Only these two inverted ranges have independent GC corroboration.
            if ((Id == "002800" && min == 310 && max == 280) || (Id == "003700" && min == 170 && max == 160))
            { MinAtp = max; MaxAtp = min; }
            else { MinAtp = null; MaxAtp = null; }
        }
        Ata = Number(p, "ATA", 254);
        Mst = Number(p, "MST", 254);
        Grind = Number(p, "MaxGrind", 254);
        NeedAtp = Number(p, "ATPRequired", 65534);
        NeedAta = Number(p, "ATARequired", 65534);
        NeedMst = Number(p, "MSTRequired", 65534);
        Flags = Number(p, "UsabilityFlags", 255);
        Special = Number(p, "Special", 40);
        ReadBonus(tables.Boost(Number(p, "StatBoostEntryIndex")));
        ReadTechniques(tables.TechBoost(Number(p, "TechBoostEntryIndex")));
    }

    internal bool? CanEquip(string name)
    {
        var allowed = EquipmentClasses.Allowed(Flags, name);
        if (allowed != true) return allowed;
        bool missing = false;
        foreach (var (stat, need) in new[] { ("ATP", NeedAtp), ("ATA", NeedAta), ("MST", NeedMst) })
        {
            if (need == 0) continue;
            if (need == null || _tables.Limit(name, stat) is not int cap) missing = true;
            else if (need.Value > cap) return false;
        }
        return missing ? null : true;
    }

    internal int? SortValue(WeaponSort sort) => sort switch
    {
        WeaponSort.MaxAtp => MaxAtp, WeaponSort.MinAtp => MinAtp, WeaponSort.Ata => Ata, WeaponSort.Stars => Stars,
        WeaponSort.NeedAtp => NeedAtp, WeaponSort.NeedAta => NeedAta, WeaponSort.NeedMst => NeedMst, _ => null
    };

    private void ReadBonus(JsonElement b)
    {
        var stat = Number(b, "Stat1");
        var amount = Number(b, "Amount1");
        // Secondary slots can be ineffective in game. Do not promise their effects.
        PartialBonus = Number(b, "Stat2") != 0 || Number(b, "Amount2") != 0;
        if (amount is not int n || stat == null) { Mst = null; PartialBonus = true; return; }
        switch (stat)
        {
            case 0 when n == 0: break;
            case 3: Bonuses.Add(("EVP", n)); break;
            case 4: Bonuses.Add(("DFP", n)); break;
            case 5: Mst += n; break;
            case 6: PartialBonus = true; break; // HP scaling not established for this GC build
            case 7: Bonuses.Add(("LCK", n)); break;
            case 8:
                Mst += n;
                foreach (var s in new[] { "DFP", "EVP", "LCK" }) Bonuses.Add((s, n));
                break;
            case 11: Bonuses.Add(("EVP", -n)); break;
            default: Mst = null; PartialBonus = true; break;
        }
    }

    private void ReadTechniques(JsonElement b)
    {
        for (int i = 1; i <= 3; i++)
        {
            var tech = Number(b, "TechNum" + i);
            if (tech == 255) continue;
            var flags = Number(b, "Flags" + i);
            var amount = Field(b, "Amount" + i);
            if (tech is not int id || amount.ValueKind != JsonValueKind.Number || !amount.TryGetDouble(out double value)
                || !double.IsFinite(value) || value <= 0 || value > 1)
            { PartialBonus = true; continue; }
            if (id == 18 && flags == 1 && value == 1) Techniques.Add((id, 0, false, true));
            else if (flags == 0 && (id <= 9 || id is 10 or 13 or 15 or 16) &&
                     Math.Abs(value * 100 - Math.Round(value * 100)) < 0.001)
                Techniques.Add((id, (int)Math.Round(value * 100), id >= 10, false));
            else PartialBonus = true;
        }
    }

    // Scope: original GC I & II, including historical online rewards. See
    // Tests/V18.2-Audit.md for the closed set of reviewed codes and exclusions.
    private static WeaponAccess Classify(EncyclopediaItem item)
    {
        if (item.Placeholder) return WeaponAccess.Technical;
        int series = Convert.ToInt32(item.Id.Substring(2, 2), 16);
        int variant = Convert.ToInt32(item.Id[4..], 16);
        if (series is (>= 0x70 and <= 0x88) or (>= 0xA5 and <= 0xA9))
            return variant == 0 ? WeaponAccess.EsBase : variant <= 16 ? WeaponAccess.EsOption : WeaponAccess.Unknown;
        if (item.Id is "009D00" or "009E00" or "009F00") return WeaponAccess.Unavailable;
        if (item.Id is "006F00" or "003100" or "003700" or "008E01" or "006300" or "002F01" or "000D02"
            or "006100" or "000F03" or "004700" or "004501" or "004A00" or "001501" or "004E01"
            or "006D01" or "005800" or "002400" or "005D00" or "005F00" or "006E00" or "00A400")
            return WeaponAccess.Online;
        if (series is >= 1 and <= 12 && variant < (series <= 9 ? 5 : 4)) return WeaponAccess.Standard;
        int lastReviewed = series switch
        {
            >= 1 and <= 9 => 7, >= 10 and <= 12 => 6, 0x0D or 0x0E or 0x8A or 0x8B or 0xA2 => 2,
            0x0F or 0x89 or 0x8C => 3, 0x10 => 6, 0x11 or 0x15 or 0x2F or 0x45 or 0x4E or 0x56 or 0x6D or 0x8E => 1,
            0x8F or 0x90 => 8, 0x93 => 9, (>= 0x12 and <= 0x6F) or (>= 0x89 and <= 0xA4) => 0, _ => -1
        };
        return variant <= lastReviewed ? WeaponAccess.Referenced : WeaponAccess.Unknown;
    }
}
