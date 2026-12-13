using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;

namespace PioneerPlanner.Services;

internal enum ItemSection { All, Weapon, Armor, Shield, Unit, Mag, Consumable, Other }

// Read-only projections. Id is the only join key for future links to builds, drops
// or personal records. Keep ownership and targets out of this catalog.
internal sealed record ItemCategory(ItemSection Section, string Label, int Count,
    WeaponFamily? Family = null, bool Expanded = false, DefenseFamily? Defense = null, string? UnitFamily = null, string? ItemFamily = null)
{
    public bool IsFamily => Family.HasValue || Defense.HasValue || UnitFamily != null || ItemFamily != null;
    public bool IsWeaponRoot => Section == ItemSection.Weapon && !IsFamily;
    public bool IsExpandableRoot => !IsFamily && (Section is ItemSection.Weapon or ItemSection.Armor or ItemSection.Shield or ItemSection.Unit or ItemSection.Mag or ItemSection.Consumable or ItemSection.Other);
    public string ExpansionGlyph => Expanded ? "▾" : "▸";
}
internal sealed record ItemFactLink(int Start, int Length, string ItemId);
internal sealed record ItemFact(string Label, string Value, string? Stat = null)
{
    internal ItemFactLink? FirstLink { get; init; }
    internal ItemFactLink? SecondLink { get; init; }
    internal IEnumerable<ItemFactLink> Links
    {
        get { if (FirstLink is { } first) yield return first; if (SecondLink is { } second) yield return second; }
    }
}
internal sealed record ItemRow(EncyclopediaItem Item, ItemSection Section, string Name,
    string? Preview, string? Warning, WeaponData? Weapon = null, ArmorData? Armor = null, ShieldData? Shield = null, UnitData? Unit = null)
{
    public string Id => Item.Id;
}

internal sealed partial class EncyclopediaBrowser
{
    private readonly EncyclopediaCatalog _catalog;
    private readonly bool _french;
    private readonly Dictionary<string, ItemRow> _rows;
    private string T(string key) => Loc.T(key, _french);
    internal IReadOnlyList<ItemCategory> Categories { get; }
    internal IReadOnlyList<ItemCategory> WeaponCategories { get; }
    internal IReadOnlyList<ItemCategory> ArmorCategories { get; }
    internal IReadOnlyList<ItemCategory> ShieldCategories { get; }
    internal IReadOnlyList<ItemCategory> UnitCategories { get; }
    private readonly Dictionary<ItemSection, ItemCategory[]> _itemFamilies = new();
    internal static bool HasItemFamilies(ItemSection section) => section is ItemSection.Mag or ItemSection.Consumable or ItemSection.Other;
    internal IReadOnlyList<ItemCategory> ItemFamilies(ItemSection section) =>
        _itemFamilies.TryGetValue(section, out var families) ? families : Array.Empty<ItemCategory>();

    internal EncyclopediaBrowser(EncyclopediaCatalog catalog, bool french)
    {
        _catalog = catalog;
        _french = french;
        var items = catalog.All.Where(x => !x.Placeholder || x.Category == "weapon").ToArray();
        // A shared label only controls the preview. Even identical text IDs can
        // refer to distinct codes, with no evidence of separate obtainable items.
        var repeatedText = items.GroupBy(x => (x.Category, x.TextId, x.EnglishName))
            .Where(g => g.Count() > 1).SelectMany(g => g.Select(item => item.Id)).ToHashSet(StringComparer.Ordinal);
        _rows = new(StringComparer.Ordinal);
        foreach (var group in items.GroupBy(x => x.Name(french).Trim(), StringComparer.OrdinalIgnoreCase))
        {
            bool preview = group.Select(x => x.Description(french)).Distinct().Skip(1).Any();
            foreach (var item in group)
            {
                if (item.Category == "weapon")
                {
                    var weapon = new WeaponData(item, catalog.Equipment);
                    var name = item.Placeholder ? T("Weapon.Placeholder") : item.Name(french).Trim();
                    var hint = weapon.Access is WeaponAccess.EsBase or WeaponAccess.EsOption
                        ? "ES · " + SpecialName(weapon) : preview ? item.Description(french) : null;
                    _rows.Add(item.Id, new(item, ItemSection.Weapon, name, hint, WeaponWarning(weapon), weapon));
                    continue;
                }
                var shield = item.Category == "shield" ? new ShieldData(item, catalog.Equipment) : null;
                string? warning = item.Id switch
                {
                    "0230" or "010227" or "030E01" or "031002"
                        => T("Items.SpecialWarning"),
                    _ when shield?.Access == ShieldAccess.Variant => T("Shield.VariantWarning"),
                    _ when repeatedText.Contains(item.Id) => T("Items.SharedWarning"),
                    _ => null
                };
                _rows.Add(item.Id, new(item, Classify(item), item.Name(french).Trim(),
                    preview ? item.Description(french) : null, warning,
                    Armor: item.Category == "armor" ? new ArmorData(item, catalog.Equipment) : null, Shield: shield,
                    Unit: item.Category == "unit" ? new UnitData(item, catalog.Equipment) : null));
            }
        }
        var visible = _rows.Values.Where(r => r.Weapon?.Visible != false).ToArray();
        Categories = Enum.GetValues<ItemSection>().Select(section => new ItemCategory(section,
            T("Items." + section), section == ItemSection.All ? visible.Length : visible.Count(r => r.Section == section))).ToArray();
        // Counts use the same normal visibility policy as the root categories,
        // independent of search and advanced filters. Unknown families remain in the root.
        WeaponCategories = Enum.GetValues<WeaponFamily>().Select(family => new ItemCategory(
            ItemSection.Weapon, FamilyName(family), visible.Count(r => r.Weapon?.Family == family), family))
            .ToArray();
        ItemCategory[] DefenseCategories(ItemSection section, params DefenseFamily[] families) => families.Select(f =>
            new ItemCategory(section, T("Defense.Family." + f), visible.Count(row => row.Section == section &&
                DefensiveFilter.Data(row) is { } d && DefensiveFilter.FamilyOf(d) == f), Defense: f)).ToArray();
        ArmorCategories = DefenseCategories(ItemSection.Armor, DefenseFamily.Standard, DefenseFamily.Other);
        ShieldCategories = DefenseCategories(ItemSection.Shield, DefenseFamily.Standard, DefenseFamily.Merge, DefenseFamily.Other, DefenseFamily.Variant);
        UnitCategories = new[] { "Stats", "Resistance", "Recovery", "Technique", "Battle", "Cure", "Unknown" }
            .Select(f => new ItemCategory(ItemSection.Unit, T("Unit.Family." + f),
                visible.Count(r => r.Unit?.Family == f), UnitFamily: f)).Where(c => c.Count > 0).ToArray();
        foreach (var section in new[] { ItemSection.Mag, ItemSection.Consumable, ItemSection.Other })
            _itemFamilies[section] = visible.Where(r => r.Section == section)
                .GroupBy(r => BrowsingFamily(r.Item))
                .Select(g => new ItemCategory(section, T(g.Key), g.Count(), ItemFamily: g.Key))
                .OrderBy(c => c.ItemFamily == "Items.Unclassified")
                .ThenBy(c => c.Label, StringComparer.Create(CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US"), true))
                .ToArray();
    }

    internal ItemRow[] Search(string? query, ItemSection section, WeaponFilter? filter = null, DefensiveFilter? defense = null, UnitFilter? units = null, string? itemFamily = null)
    {
        // Filters apply only in Weapons. The normal visibility policy also applies in All.
        var options = section == ItemSection.Weapon && filter != null ? filter : new WeaponFilter();
        EncyclopediaItemId.TryNormalize(query, out var exact);
        var rows = _catalog.Search(query, french: _french, includePlaceholders: true)
            .Where(item => _rows.ContainsKey(item.Id)).Select(item => _rows[item.Id])
            .Where(row => (section == ItemSection.All || row.Section == section) &&
                (row.Weapon == null || options.Matches(row.Weapon, row.Id == exact)) &&
                (!HasItemFamilies(section) || itemFamily == null || BrowsingFamily(row.Item) == itemFamily));
        // The technical slot has a localized display name instead of the raw placeholder.
        if (options.Scope == WeaponScope.AllCodes)
            rows = rows.OrderBy(r => r.Name, StringComparer.Create(
                CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US"), true)).ThenBy(r => r.Id, StringComparer.Ordinal);
        // Stable sorting preserves the localized name/code tie-break.
        if (options.Sort != WeaponSort.Name)
        {
            int? Key(ItemRow r) => r.Weapon?.SortValue(options.Sort);
            var knownFirst = rows.OrderBy(r => Key(r) == null);
            bool ascending = options.Sort is WeaponSort.NeedAtp or WeaponSort.NeedAta or WeaponSort.NeedMst;
            var sorted = ascending ? knownFirst.ThenBy(Key) : knownFirst.ThenByDescending(Key);
            string label = T("Weapon.Sort." + options.Sort).TrimEnd('↑', '↓', ' ');
            rows = sorted.Select(r => r with
            {
                Preview = label + " " + Value(Key(r)) + (r.Preview == null ? "" : " · " + r.Preview)
            });
        }
        if ((section is ItemSection.Armor or ItemSection.Shield) && defense != null)
        {
            rows = rows.Where(row => DefensiveFilter.Data(row) is { } d && defense.Matches(d));
            if (defense.Sort != DefenseSort.Name)
            {
                int? Key(ItemRow row) => DefensiveFilter.Data(row) is { } d ? DefensiveFilter.SortValue(d, defense.Sort) : null;
                var knownFirst = rows.OrderBy(r => Key(r) == null);
                var sorted = defense.Sort == DefenseSort.Level ? knownFirst.ThenBy(Key) : knownFirst.ThenByDescending(Key);
                string label = T("Defense.Sort." + defense.Sort).TrimEnd('↑', '↓', ' ');
                rows = sorted.Select(row => row with
                {
                    Preview = label + " " + Value(Key(row)) + (row.Preview == null ? "" : " · " + row.Preview)
                });
            }
        }
        if (section == ItemSection.Unit && units != null)
        {
            rows = rows.Where(row => row.Unit is { } u && units.Matches(u));
            if (units.Sort != UnitSort.Name)
            {
                decimal? Key(ItemRow row) => row.Unit is { } u ? UnitFilter.SortValue(u, units.Sort) : null;
                var knownFirst = rows.OrderBy(r => Key(r) == null);
                var sorted = UnitFilter.Ascending(units.Sort) ? knownFirst.ThenBy(Key) : knownFirst.ThenByDescending(Key);
                string label = T("Unit.Sort." + units.Sort).TrimEnd('↑', '↓', ' ');
                string Format(decimal? value) => value is decimal n
                    ? n.ToString("0.#", CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US")) +
                        (units.Sort == UnitSort.Battle ? " %" : UnitFilter.Ascending(units.Sort) ? " s" : units.Sort == UnitSort.Stars ? " ★" : "")
                    : Unknown;
                rows = sorted.Select(row => row with
                {
                    Preview = label + " " + Format(Key(row)) + (row.Preview == null ? "" : " · " + row.Preview)
                });
            }
        }
        return rows.ToArray();
    }

    internal static ItemRow? Select(IReadOnlyList<ItemRow> rows, string? previousId, string? query)
    {
        // A four-digit MAG code can also be a substring of a six-digit item code.
        if (EncyclopediaItemId.TryNormalize(query, out var id) && rows.FirstOrDefault(r => r.Id == id) is { } exact)
            return exact;
        return rows.FirstOrDefault(row => row.Id == previousId) ?? rows.FirstOrDefault();
    }

    // A browsing convention for the mixed 'tool' category. Unmapped families
    // remain under Other. No consumption, availability or drop rule follows from it.
    private static ItemSection Classify(EncyclopediaItem item) => item.Category switch
    {
        "weapon" => ItemSection.Weapon,
        "armor" => ItemSection.Armor,
        "shield" => ItemSection.Shield,
        "unit" => ItemSection.Unit,
        "mag" => ItemSection.Mag,
        "tool" when item.Id[..4] is "0300" or "0301" or "0302" or "0303" or "0304" or "0305"
            or "0306" or "0307" or "0308" or "0309" or "030A" or "030B" or "030F" => ItemSection.Consumable,
        _ => ItemSection.Other
    };

    // Limit subcategories to identifiable families in the supplied catalog.
    // Do not interpret unknown weapon/armor flags or infer effects from a name.
    private static string? Subtype(EncyclopediaItem item)
    {
        if (item.Category == "mag")
        {
            int form = Convert.ToInt32(item.Id[2..], 16);
            if (form == 0) return "Mag.InitialMag";
            if (form is >= GameConstants.FirstRareForm and <= GameConstants.LastRareForm) return "Mag.EpisodeIIRare";
            if (MagCells.Rules.Any(r => r.Target == form || r.OddTarget == form)) return "Items.CellForm";
            return MagCells.IsNormal(form) ? "Items.NormalMag" : null;
        }
        if (IsMagCellItem(item)) return "Items.Cell";
        if (IsAmplifierItem(item)) return "Amplifier.Subtype";
        if (IsCombinationMaterial(item)) return "Combination.Subtype";
        return item.Id[..4] switch
        {
            "0300" or "0301" or "0303" or "0304" or "0305" or "0306" => "Items.Recovery",
            "0302" => "Items.TechDisk", "030A" => "Items.Grinder", "030B" => "Items.Material",
            "030D" => "Items.EnemyPart", "0316" => "Items.MusicDisk",
            _ => null
        };
    }

    // Stable localization keys also identify mutually exclusive browsing groups.
    // These are catalog groupings, not claims about obtainability or usability.
    internal static string BrowsingFamily(EncyclopediaItem item)
    {
        if (Subtype(item) is string subtype) return subtype;
        if (item.Category != "tool") return "Items.Unclassified";
        return item.Id[..4] switch
        {
            "0307" or "0308" or "0309" => "Items.Utility",
            "030F" => "Items.SlotUpgrade",
            "0310" => "Items.PhotonItems",
            "0311" => "Items.KatanaBooks",
            "0312" or "0314" => "Items.EventItems",
            "0313" or "0315" => "Items.Gifts",
            "0317" => "Items.Reports",
            _ => "Items.Unclassified"
        };
    }

    // Only populated fields are rendered. Further interpreted facts can be
    // added here without changing item identity, selection or the list template.
    internal IReadOnlyList<ItemFact> Facts(ItemRow row)
    {
        var item = row.Item;
        var facts = new List<ItemFact> { new(T("Items.Category"), T("Items." + row.Section)) };
        if (row.Weapon is WeaponData weapon)
        {
            AddWeaponFacts(facts, item, weapon);
            AddResultCombinationFacts(facts, item);
            return facts;
        }
        if (row.Armor is ArmorData armor)
        {
            AddArmorFacts(facts, item, armor);
            AddResultCombinationFacts(facts, item);
            return facts;
        }
        if (row.Shield is ShieldData shield)
        {
            AddShieldFacts(facts, item, shield);
            AddBarrierAmplifierFacts(facts, item);
            AddResultCombinationFacts(facts, item);
            return facts;
        }
        if (row.Unit is UnitData unit)
        {
            AddUnitFacts(facts, item, unit);
            return facts;
        }
        // Match the sidebar family, including non-specialized and unclassified entries.
        if (HasItemFamilies(row.Section))
            facts.Add(new(T("Items.Subtype"), T(BrowsingFamily(item))));
        facts.Add(new(T("Items.Code"), item.Id));
        var alternate = item.Name(!_french).Trim();
        if (alternate != row.Name) facts.Add(new(T("Items.OtherName"), alternate));
        if (row.Section == ItemSection.Mag && item.Parameters.TryGetProperty("FeedTable", out var table) &&
            table.ValueKind == JsonValueKind.Number && table.TryGetInt32(out int number) && number is >= 0 and < 8)
            facts.Add(new(T("Mag.FeedingTable").Trim(), (number + 1).ToString(CultureInfo.InvariantCulture)));
        if (row.Section == ItemSection.Consumable) AddConsumableFacts(facts, item);
        if (row.Section == ItemSection.Other && IsMagCellItem(item)) AddMagCellFacts(facts, item);
        if (row.Section == ItemSection.Other && IsAmplifierItem(item)) AddAmplifierFacts(facts, item);
        if (row.Section == ItemSection.Other && (IsEnemyPartItem(item) || IsCombinationMaterial(item))) AddCombinationFacts(facts, item);
        if (item.Description(_french) is string description) facts.Add(new(T("Items.Description"), description));
        return facts;
    }
}
