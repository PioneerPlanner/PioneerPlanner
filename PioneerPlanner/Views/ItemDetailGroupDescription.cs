using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

// View-only classification. No changes to the catalog, facts or their raw values.
internal sealed class ItemDetailGroupDescription : GroupDescription
{
    internal static readonly string[] Order = { "Identity", "Stats", "Requirements", "Resists", "Effects", "Combinations", "Other", "Description" };
    private readonly bool _french;
    public ItemDetailGroupDescription(bool french) => _french = french;

    public override object GroupNameFromItem(object item, int level, CultureInfo culture) =>
        Loc.T("Items.DetailGroup." + (item is ItemFact fact ? GroupKey(fact, _french) : "Other"), _french);

    internal static string GroupKey(ItemFact fact, bool french)
    {
        string label = fact.Label;
        bool Is(params string[] keys) => keys.Any(key => label == Loc.T(key, french));
        if (Is("Items.Description")) return "Description";
        if (Is("Items.Category", "Items.Subtype", "Items.Code", "Items.OtherName", "Weapon.Availability", "Weapon.BaseCode", "Weapon.Family", "Weapon.Stars", "CellFact.Availability", "Combination.Availability")) return "Identity";
        if (Is("Weapon.Required", "Weapon.BelowCap", "Weapon.Classes", "Armor.Level", "Armor.Slots", "Unit.Requirement", "CellFact.Requirements", "CellFact.Sections", "Consumable.Budget")) return "Requirements";
        if (label is "EFR" or "EIC" or "ETH" or "EDK" or "ELT") return "Resists";
        if (Is("Defense.Recipe", "Combination.Recipe", "Combination.CreatedFrom", "Combination.Method", "Combination.Result", "Combination.Notes", "Amplifier.PossibleMerge", "Amplifier.MergeMethod", "Amplifier.Incomplete", "CellFact.Result")) return "Combinations";
        if (Is("Weapon.Special", "Weapon.Notes", "Weapon.Tech", "Defense.Set", "Unit.Effect", "Unit.BattleRate", "Unit.RecoveryRate", "Unit.TechLevels", "Consumable.Effect")) return "Effects";
        if (Is("Weapon.Grind", "Armor.Dfp", "Armor.Evp", "Defense.BaseDfp", "Defense.BaseEvp", "Defense.Bonus") ||
            label is "ATP" or "ATA" or "MST" or "DFP" or "EVP" or "LCK" or "HP" or "TP" or "ATP (min – max)" ||
            label.StartsWith(Loc.T("Unit.Variant", french) + " ", StringComparison.Ordinal)) return "Stats";
        return "Other";
    }
}

internal sealed class ItemDetailTemplateSelector : DataTemplateSelector
{
    private readonly DataTemplate _compact, _full;
    private readonly bool _useCompact, _french;

    public ItemDetailTemplateSelector(DataTemplate compact, DataTemplate full, bool useCompact, bool french)
    {
        _compact = compact;
        _full = full;
        _useCompact = useCompact;
        _french = french;
    }

    public override DataTemplate SelectTemplate(object item, DependencyObject container) =>
        _useCompact && item is ItemFact fact && ItemDetailGroupDescription.GroupKey(fact, _french) is ("Identity" or "Stats" or "Requirements" or "Resists")
            ? _compact : _full;
}
