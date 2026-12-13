using System;
using System.Collections.Generic;
using System.Linq;

namespace PioneerPlanner.Services;

// Read-only evaluation of the encoded equipment conditions, not acquisition or
// a simulation of changing equipment. Values must exclude the candidate item.
internal enum EligibilityState { Met, Unmet, Unknown }
internal sealed record EquipmentProfile(string? ClassName, int? Level, int? Atp, int? Ata, int? Mst);
internal sealed record EquipmentCondition(string Key, EligibilityState State, int? Current = null, int? Required = null);
internal sealed record EquipmentEligibilityResult(IReadOnlyList<EquipmentCondition> Conditions)
{
    internal EligibilityState State => Conditions.Any(c => c.State == EligibilityState.Unmet) ? EligibilityState.Unmet
        : Conditions.Count == 0 || Conditions.Any(c => c.State == EligibilityState.Unknown) ? EligibilityState.Unknown : EligibilityState.Met;
}
internal static class EquipmentEligibility
{
    internal static bool Supports(ItemRow? row) => row?.Weapon != null || row?.Armor != null || row?.Shield != null;
    private static EligibilityState StateOf(bool? value) => value switch
    {
        true => EligibilityState.Met, false => EligibilityState.Unmet, _ => EligibilityState.Unknown
    };
    // Shared by the read-only class matrix and the retained evaluation service.
    internal static EligibilityState ClassState(ItemRow row, string name) => StateOf(
        row.Weapon is { } w ? w.CanEquip(name) : DefensiveFilter.Data(row)?.CanEquip(name));
    private static EquipmentCondition Threshold(string key, int? current, int? required)
    {
        // Zero is a genuine absence of a minimum; null is not zero.
        var state = required == 0 ? EligibilityState.Met
            : StateOf(current is int c && c >= 0 && required is int r && r >= 0 ? c >= r : (bool?)null);
        return new(key, state, current, required);
    }
    internal static EquipmentEligibilityResult Evaluate(ItemRow row, EquipmentProfile profile)
    {
        var conditions = new List<EquipmentCondition>();
        string name = profile.ClassName ?? string.Empty;
        if (row.Weapon is { } w)
        {
            conditions.Add(new("Class", ClassState(row, name)));
            conditions.Add(Threshold("ATP", profile.Atp, w.NeedAtp));
            conditions.Add(Threshold("ATA", profile.Ata, w.NeedAta));
            conditions.Add(Threshold("MST", profile.Mst, w.NeedMst));
        }
        else if (DefensiveFilter.Data(row) is { } d)
        {
            conditions.Add(new("Class", ClassState(row, name)));
            conditions.Add(Threshold("Level", profile.Level is >= 1 and <= 200 ? profile.Level : null, d.RequiredLevel));
        }
        return new(conditions.AsReadOnly());
    }
}
