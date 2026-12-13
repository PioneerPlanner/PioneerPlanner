using System;
using System.Linq;

namespace PioneerPlanner.Services;

internal enum UnitScope { All, Documented, Uncertain }
internal enum UnitSort { Name, Stars, ATP, DFP, MST, ATA, EVP, LCK, HP, TP, EFR, EIC, ETH, EDK, ELT,
    Battle, Technique, HpRecovery, TpRecovery, PbRecovery }

// A filter on the base model only; never compare unlike effects or create variant IDs.
internal sealed record UnitFilter(string? Family = null, int? Stars = null, UnitScope Scope = UnitScope.All,
    UnitSort Sort = UnitSort.Name)
{
    internal bool Matches(UnitData unit) => (Family == null || unit.Family == Family) &&
        (!Stars.HasValue || unit.Stars == Stars) && (Scope switch
        {
            UnitScope.All => true,
            UnitScope.Documented => unit.Documented,
            UnitScope.Uncertain => !unit.Documented,
            _ => false
        });

    internal static bool Ascending(UnitSort sort) => sort is UnitSort.HpRecovery or UnitSort.TpRecovery or UnitSort.PbRecovery;

    internal static decimal? SortValue(UnitData unit, UnitSort sort) => sort switch
    {
        UnitSort.Name => null,
        UnitSort.Stars => unit.Stars,
        UnitSort.Battle => unit.HistoricalBattlePercent,
        UnitSort.Technique => unit.Stat == 18 && unit.Amount is >= 1 and <= 3 ? unit.Amount : null,
        UnitSort.HpRecovery => unit.Stat == 15 ? unit.IndicativeRecoverySeconds : null,
        UnitSort.TpRecovery => unit.Stat == 16 ? unit.IndicativeRecoverySeconds : null,
        UnitSort.PbRecovery => unit.Stat == 17 ? unit.IndicativeRecoverySeconds : null,
        _ => unit.Bonuses().Where(b => b.Stat == sort.ToString()).Select(b => (decimal?)b.Amount).FirstOrDefault()
    };
}
