using System.Collections.Generic;
using System.Linq;

namespace PioneerPlanner.Services;

internal sealed partial class EncyclopediaBrowser
{
    private void AddArmorFacts(List<ItemFact> facts, EncyclopediaItem item, ArmorData a) =>
        AddDefensiveFacts(facts, item, a, "Armor.Access." + a.Access, true);

    private void AddShieldFacts(List<ItemFact> facts, EncyclopediaItem item, ShieldData s) =>
        AddDefensiveFacts(facts, item, s, "Shield.Access." + s.Access, false);

    private void AddDefensiveFacts(List<ItemFact> facts, EncyclopediaItem item,
        DefensiveEquipmentData a, string accessKey, bool hasSlots)
    {
        void Add(string key, string value, string? stat = null) => facts.Add(new(T(key), value, stat));
        string Range(int? min, int? max) => min == max && min.HasValue ? Value(min) : Value(min) + " – " + Value(max);
        Add("Items.Code", a.Id);
        Add("Weapon.Availability", T(accessKey));
        Add("Weapon.Stars", a.Stars is int stars ? stars + " ★" : Unknown, a.Stars.HasValue ? "Rarity" : null);
        Add(a.HasNonDropDefense ? "Defense.BaseDfp" : "Armor.Dfp", a.HasNonDropDefense ? Value(a.MinDfp) : Range(a.MinDfp, a.MaxDfp), "DFP");
        Add(a.HasNonDropDefense ? "Defense.BaseEvp" : "Armor.Evp", a.HasNonDropDefense ? Value(a.MinEvp) : Range(a.MinEvp, a.MaxEvp));
        if (a.HistoricalOnlineOnly) Add("Weapon.Notes", T("Defense.HistoricalOnline"));
        if (a.CombinationWithoutBonus) Add("Weapon.Notes", T("Defense.FixedCombination"));
        if (a.InheritsDefenseBonuses && !a.Effects.IsMerge) Add("Weapon.Notes", T("Defense.Inherited"));
        Add("Armor.Level", Value(a.RequiredLevel));
        if (hasSlots) Add("Armor.Slots", T("Armor.SlotRule"));
        foreach (var (stat, n) in new[] { ("EFR", a.Efr), ("EIC", a.Eic), ("ETH", a.Eth), ("EDK", a.Edk), ("ELT", a.Elt) })
            facts.Add(new(stat, Value(n), n.HasValue ? (n.Value < 0 ? "Negative" : stat) : null));
        var eligible = GameConstants.Classes.Where(c => a.CanEquip(c) == true).ToArray();
        var classes = eligible.Length == GameConstants.Classes.Length ? T("Weapon.AllClasses") : string.Join(", ", eligible);
        if (GameConstants.Classes.Any(c => a.CanEquip(c) == null))
            classes = classes.Length == 0 ? Unknown : classes + " · " + T("Weapon.Incomplete");
        Add("Weapon.Classes", classes.Length == 0 ? T("Armor.NoClass") : classes);
        var effects = a.Effects;
        foreach (var bonus in effects.Bonuses)
            Add("Defense.Bonus", bonus.Stat + " " + Signed(bonus.Amount), bonus.Amount < 0 ? "Negative" : bonus.Amount > 0 ? "Positive" : null);
        foreach (var tech in effects.Techniques)
        {
            string? name = _catalog.Equipment.Technique(tech.Tech, _french);
            Add("Weapon.Tech", name == null ? Unknown : name + " · " + T(tech.Range ? "Weapon.Range" : "Weapon.Damage") + " +" + tech.Percent + " %", name != null && tech.Percent > 0 ? "Positive" : null);
        }
        if (effects.IsMerge)
        {
            Add("Weapon.Notes", T("Defense.Inherited"));
            if (_catalog.Equipment.MergeRecipe(a.Id) is { } recipe &&
                _catalog.Find(recipe.Base) is { Placeholder: false } basis &&
                _catalog.Find(recipe.Material) is { Placeholder: false } material)
                facts.Add(LinkedCombination("Defense.Recipe", basis.Id, material.Id, separator: " + "));
            else Add("Defense.Recipe", Unknown);
        }
        if (effects.EffectKey is string key) Add("Weapon.Notes", T("Defense.Effect." + key));
        if (effects.SetCodes.Length > 0)
        {
            var names = effects.SetCodes.Select(id => _catalog.Find(id)).ToArray();
            if (names.All(x => x != null && !x.Placeholder))
                Add("Defense.Set", string.Join(" + ", names.Select(x => x!.Name(_french).Trim() + " (" + x!.Id + ")")) + " · " + T(effects.DoubleSet ? "Defense.DoubleSet" : "Defense.TripleSet"));
        }
        if (effects.Partial) Add("Weapon.Notes", T("Defense.Partial"));
        else if (a.Stars is >= 9 && effects.Bonuses.Count == 0 && effects.Techniques.Count == 0 && effects.EffectKey == null && effects.SetCodes.Length == 0)
            Add("Weapon.Notes", T("Defense.NotAudited"));
        if (item.Description(_french) is string description) Add("Items.Description", description);
    }
}
