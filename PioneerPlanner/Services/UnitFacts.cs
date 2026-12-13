using System.Collections.Generic;
using System.Globalization;

namespace PioneerPlanner.Services;

internal sealed partial class EncyclopediaBrowser
{
    private void AddUnitFacts(List<ItemFact> facts, EncyclopediaItem item, UnitData u)
    {
        void Add(string key, string value, string? stat = null) => facts.Add(new(T(key), value, stat));
        Add("Items.Code", u.Id);
        Add("Weapon.Availability", T(u.Documented ? "Unit.Referenced" : "Unit.Unverified"));
        Add("Weapon.Family", T("Unit.Family." + u.Family));
        Add("Weapon.Stars", u.Stars is int stars ? stars + " ★" : Unknown, u.Stars.HasValue ? "Rarity" : null);
        Add("Unit.Requirement", T("Unit.Slot"));
        foreach (var bonus in u.Bonuses())
            facts.Add(new(bonus.Stat, bonus.Amount.ToString("+0.#;-0.#;0", CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US")),
                bonus.Amount > 0 ? "Positive" : bonus.Amount < 0 ? "Negative" : null));
        if (u.Stat == 8 && u.Amount is int n && n % 10 != 0) Add("Weapon.Notes", T("Unit.FractionalAta"));
        var variants = u.VariantBonuses();
        if (variants.Count > 0)
        {
            var stat = u.Bonuses()[0].Stat;
            foreach (var variant in variants)
                facts.Add(new(T("Unit.Variant") + " " + variant.Suffix, stat + " " + Signed(variant.Amount), "Positive"));
            Add("Weapon.Notes", T("Unit.VariantScope"));
        }
        else if (u.Modifier is > 0) Add("Weapon.Notes", T("Unit.ModifiersPending"));
        if (u.Stat is 1 or 5 or 8 or 16 or 18) Add("Weapon.Notes", T("Unit.Android"));
        if (u.EffectKey is string key)
        {
            Add("Unit.Effect", T("Unit.Effect." + key));
            if (u.Stat == 18 && u.Amount is >= 1 and <= 3) Add("Unit.TechLevels", Signed(u.Amount), "Positive");
            if (u.HistoricalBattlePercent is int percent)
            {
                Add("Unit.BattleRate", Signed(percent) + " %", "Positive");
                Add("Weapon.Notes", T("Unit.BattleStack"));
                Add("Weapon.Notes", T("Unit.BattleCaveat"));
            }
            else if (u.Stat == 19) Add("Weapon.Notes", T("Unit.TimingPending"));
            if (u.IndicativeRecoverySeconds is int seconds)
            {
                string resource = u.Stat == 15 ? "HP" : u.Stat == 16 ? "TP" : "PB";
                Add("Unit.RecoveryRate", string.Format(CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US"),
                    T("Unit.RecoveryFormat"), resource, seconds));
                Add("Weapon.Notes", T("Unit.RecoveryCaveat"));
            }
            else if (u.Stat is 15 or 16 or 17) Add("Weapon.Notes", T("Unit.TimingPending"));
            if (u.Stat == 18) Add("Weapon.Notes", T("Unit.TechCap"));
            if (u.Stat is >= 22 and <= 27) Add("Weapon.Notes", T("Unit.CureScope"));
        }
        if (u.Stat is null || u.Amount is null || u.Family == "Unknown") Add("Weapon.Notes", T("Unit.UnknownEffect"));
        if (item.Description(_french) is string description) Add("Items.Description", description);
    }
}
