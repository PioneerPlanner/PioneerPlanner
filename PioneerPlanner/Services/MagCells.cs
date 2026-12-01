using System;
using System.Linq;
using System.Collections.Generic;

namespace PioneerPlanner.Services;

/// <summary>Item-use evolutions, based on PSO Episode I & II Plus (GC, JP).
/// Cell acquisition, equipment restrictions and availability on individual servers are not simulated.</summary>
internal static class MagCells
{
    internal sealed record Rule(string ItemId, int Target, int MinMagLevel = 0,
        int MinOwnerLevel = 0, int RequiredForm = -1, bool NormalOnly = false,
        bool ThirdFormOnly = false, int MinIQ = 0, int MinSync = 0,
        int StatThreshold = 0, int StatCount = 0, int OddTarget = -1);

    internal static IReadOnlyList<Rule> Rules { get; } = Array.AsReadOnly(new Rule[]
    {
        new("030C00",33,100,NormalOnly:true,OddTarget:29),
        new("030C01",39,100,NormalOnly:true,OddTarget:34),
        new("030C02",40,NormalOnly:true,StatThreshold:70,StatCount:2),
        new("030C03",41,100,NormalOnly:true),
        new("030C04",42,120,NormalOnly:true,MinIQ:180,MinSync:110),
        new("030C05",43,NormalOnly:true,StatThreshold:35,StatCount:4),
        new("030E0B",44,50,ThirdFormOnly:true),
        new("030E26",45,50,ThirdFormOnly:true),
        new("030E0D",46,100,ThirdFormOnly:true),
        new("030E0E",47,100,ThirdFormOnly:true),
        new("030E0E",56,100,RequiredForm:47),
        new("030E11",49,MinOwnerLevel:60,RequiredForm:0),
        new("030E12",50,60,70,49),
        new("030E13",51,70,80,50),
        new("030E14",52,90,90,51),
        new("030E15",53,100,100,52),
        new("030E0F",54,50,RequiredForm:10),
        new("030E10",55,50,RequiredForm:28),
    });
    internal static bool IsCellForm(int form) => form is 29 or 33 or 34 || form is >=39 and <=56;
    internal static bool IsNormal(int form) => form >= 0 && form <=38 && !IsCellForm(form);
    internal static bool IsThirdForm(int form) => form is 5 or 6 or 7 or 8 or 9 or 10 or 12 or 16 or 17 or 18 or 19 or 21 or 22 or 23 or 24 or 28 or 30 or 31 or 32 or 35 or 36 or 37 or 38;
    internal static int Target(Rule rule, int section) => rule.OddTarget >= 0 && section % 2 == 1 ? rule.OddTarget : rule.Target;
    internal static bool CanApply(MagSimulator state, Rule rule, int section, int ownerLevel)
    {
        if (!Rules.Contains(rule) || section < 0 || section >= GameConstants.Sections.Length || ownerLevel is <1 or >200 || state.Stats.Length != 4 || state.Stats.Any(v => v < 0) || state.Level is <5 or >200) return false;
        return state.Level >= rule.MinMagLevel && ownerLevel >= rule.MinOwnerLevel &&
            (rule.RequiredForm < 0 || state.Form == rule.RequiredForm) &&
            (!rule.NormalOnly || IsNormal(state.Form)) && (!rule.ThirdFormOnly || IsThirdForm(state.Form)) &&
            state.IQ >= rule.MinIQ && state.Synchro >= rule.MinSync &&
            (rule.StatCount == 0 || state.Stats.Count(x => x / GameConstants.StatScale >= rule.StatThreshold) >= rule.StatCount);
    }
    internal static bool TryApply(MagSimulator state, Rule rule, int section, int ownerLevel)
    {
        if (!CanApply(state,rule,section,ownerLevel)) return false;
        state.Form = Target(rule,section);
        return true;
    }
}
