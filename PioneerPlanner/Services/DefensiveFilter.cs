using System;

namespace PioneerPlanner.Services;

internal enum DefenseFamily { Standard, Merge, Other, Variant }
internal enum DefenseScope { All, Documented, Uncertain, NoOfficialRoute }
internal enum DefenseSort { Name, MinDfp, MaxDfp, MinEvp, MaxEvp, Level, Stars, Efr, Eic, Eth, Edk, Elt }

// Browsing groups, not claims about availability or rarity.
internal sealed record DefensiveFilter(DefenseFamily? Family = null, int? Stars = null,
    string? Class = null, int? MaxLevel = null, DefenseScope Scope = DefenseScope.All,
    DefenseSort Sort = DefenseSort.Name)
{
    internal static DefensiveEquipmentData? Data(ItemRow row) => (DefensiveEquipmentData?)row.Armor ?? row.Shield;
    internal static DefenseFamily FamilyOf(DefensiveEquipmentData item) => item switch
    {
        ArmorData { Access: ArmorAccess.Standard } or ShieldData { Access: ShieldAccess.Standard } => DefenseFamily.Standard,
        ShieldData s when s.Effects.IsMerge => DefenseFamily.Merge,
        ShieldData { Access: ShieldAccess.Variant } => DefenseFamily.Variant,
        _ => DefenseFamily.Other
    };
    internal bool Matches(DefensiveEquipmentData item)
    {
        if (Family.HasValue && FamilyOf(item) != Family.Value) return false;
        if (Stars.HasValue && item.Stars != Stars) return false;
        if (Class != null && item.CanEquip(Class) != true) return false;
        if (MaxLevel.HasValue && (!item.RequiredLevel.HasValue || item.RequiredLevel.Value > MaxLevel.Value)) return false;
        return Scope switch
        {
            DefenseScope.All => true,
            DefenseScope.Documented => item is ArmorData { Access: ArmorAccess.Standard or ArmorAccess.Referenced }
                or ShieldData { Access: ShieldAccess.Standard or ShieldAccess.Referenced },
            DefenseScope.Uncertain => item is ArmorData { Access: ArmorAccess.Unknown }
                or ShieldData { Access: ShieldAccess.Unknown or ShieldAccess.Variant },
            DefenseScope.NoOfficialRoute => item is ShieldData { Access: ShieldAccess.NoOfficialRoute },
            _ => false
        };
    }
    internal static int? SortValue(DefensiveEquipmentData item, DefenseSort sort) => sort switch
    {
        DefenseSort.MinDfp => item.MinDfp,
        DefenseSort.MaxDfp => item.HasNonDropDefense ? null : item.MaxDfp,
        DefenseSort.MinEvp => item.MinEvp,
        DefenseSort.MaxEvp => item.HasNonDropDefense ? null : item.MaxEvp,
        DefenseSort.Level => item.RequiredLevel,
        DefenseSort.Stars => item.Stars,
        DefenseSort.Efr => item.Efr, DefenseSort.Eic => item.Eic, DefenseSort.Eth => item.Eth,
        DefenseSort.Edk => item.Edk, DefenseSort.Elt => item.Elt,
        _ => null
    };
}
