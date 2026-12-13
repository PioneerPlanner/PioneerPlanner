using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PioneerPlanner.Services;

// Localized presentation only. The filters and this sheet use the same typed data.
internal sealed partial class EncyclopediaBrowser
{
    internal string FamilyName(WeaponFamily family) => T("Items." + family);
    private string Unknown => T("Weapon.Unknown");
    private string Value(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? Unknown;
    private string Signed(int? n) => n is int v ? v.ToString("+0;-0;0", CultureInfo.InvariantCulture) : Unknown;
    private string? WeaponWarning(WeaponData w)
    {
        var notes = new List<string>();
        if (w.Access is not (WeaponAccess.Standard or WeaponAccess.Referenced))
            notes.Add(T("Weapon.Note." + w.Access));
        if (w.Access == WeaponAccess.EsOption && _catalog.Find(w.Id[..4] + "00") is { } model)
        {
            if (w.Flags is int flags && EquipmentTables.Number(model.Parameters, "UsabilityFlags", 255) is int basis && flags != basis)
                notes.Add(T("Weapon.EsClasses"));
            if (w.MaxAtp is int atp && EquipmentTables.Number(model.Parameters, "ATPMax") is int original && atp != original)
                notes.Add(T("Weapon.EsDelta"));
        }
        if (w.Id is "002300" or "005100") notes.Add(T("Weapon.FamilyNote"));
        if (w.Reversed) notes.Add(T("Weapon.Inverted"));
        if (w.PartialBonus) notes.Add(T("Weapon.Partial"));
        return notes.Count == 0 ? null : string.Join(" ", notes);
    }

    private string SpecialName(WeaponData w)
    {
        if (w.Access == WeaponAccess.EsBase) return T("Weapon.EsPlain");
        if (w.Access == WeaponAccess.EsOption)
        {
            // ES suffixes have a separate numbering scheme. Never use Special=0
            // to conclude that an ES configuration has no assigned effect.
            int index = Convert.ToInt32(w.Id[4..], 16);
            return index switch
            {
                1 => "Jellen", 2 => "Zalure", 3 => T("Weapon.RegenHp"), 4 => T("Weapon.RegenTp"),
                _ => _catalog.Equipment.Special(new[] { 26, 30, 18, 22, 38, 34, 13, 14, 40, 4, 8, 11 }[index - 5], _french) ?? Unknown
            };
        }
        if (w.Access == WeaponAccess.Standard) return T("Weapon.Variable");
        // GC-specific actions can replace even a nonzero generic special (OROTIAGITO).
        if (w.Special == 0 && (w.Id.StartsWith("008F", StringComparison.Ordinal) ||
            w.Id.StartsWith("0090", StringComparison.Ordinal) || w.Id.StartsWith("0093", StringComparison.Ordinal))
            && w.Access == WeaponAccess.Referenced) return T("Weapon.Action.None");
        var action = w.Id switch
        {
            "004500" => "Freeze", "004501" => "PierceFreeze", "001000" => "Oroti",
            "001D00" => "Psycho", "001E00" => "Heaven", "001F00" or "003800" => "Lavis",
            "003000" => "Double", "003200" or "003D00" => "Wave", "000406" => "Vjaya",
            "006200" => "Shifta", "004900" => "TwinPsy", "004A00" or "004D00" => "Drill",
            "005000" => "Wind", "005A00" => "Jellen", "005D00" => "Projectile",
            "006300" => "Gale", "006D00" or "006D01" => "Maser", "009600" => "Gal",
            "000105" or "002600" or "005200" or "005600" or "005601" or "006500" or "006800"
                or "006E00" or "008D00" or "009400" or "006F00" or "000205"
                or "00A200" or "00A201" or "00A202" or "006A00" or "006B00" or "006C00"
                or "00A400" => "None",
            _ => null
        };
        if (action != null) return T("Weapon.Action." + action);
        var cast = w.Id switch
        {
            "002200" => "Foie 4", "002400" => "Zonde 4", "002500" => "Barta 4", "002C00" => "Foie 6",
            "005100" => "Megid 1–12", "005300" => "Foie 1–10", "005400" => "Gibarta 1–10",
            "005B00" => "Gizonde 1–5", "005E00" => "Gifoie 1–10", "006000" => "Foie 3–15", _ => null
        };
        if (cast != null) return cast;
        if (w.Special is not int id || id == 0) return Unknown;
        var label = _catalog.Equipment.Special(id, _french);
        if (label == null) return Unknown;
        var effect = id switch
        {
            <= 4 => "HP", <= 8 => "TP", <= 11 => "XP", 12 => "Money", 13 => "SpendTP", 14 => "SpendHP",
            <= 18 => "Ice", <= 22 => "Paralyze", <= 26 => "Fire", <= 30 => "Lightning",
            <= 34 => "Kill", <= 38 => "Confuse", _ => "Reduce"
        };
        return label + " · " + T("Weapon.Effect." + effect);
    }

    private void AddWeaponFacts(List<ItemFact> facts, EncyclopediaItem item, WeaponData w)
    {
        void Add(string key, string value, string? stat = null) => facts.Add(new(T(key), value, stat));
        Add("Items.Code", w.Id);
        Add("Weapon.Availability", T("Weapon.Access." + w.Access));
        if (w.Access == WeaponAccess.Technical) return;
        if (w.Access == WeaponAccess.EsOption) Add("Weapon.BaseCode", w.Id[..4] + "00");
        Add("Weapon.Family", w.Family is WeaponFamily family ? FamilyName(family) : Unknown);
        Add("Weapon.Stars", w.Stars is int stars ? stars + " ★" : Unknown, w.Stars.HasValue ? "Rarity" : null);
        facts.Add(new("ATP (min – max)", Value(w.MinAtp) + " – " + Value(w.MaxAtp), "ATP"));
        facts.Add(new("ATA", Signed(w.Ata), w.Ata < 0 ? "Negative" : "ATA"));
        facts.Add(new("MST", Signed(w.Mst), w.Mst < 0 ? "Negative" : "MST"));
        foreach (var (stat, amount) in w.Bonuses) facts.Add(new(stat, Signed(amount), amount < 0 ? "Negative" : amount > 0 ? "Positive" : null));
        Add("Weapon.Grind", Signed(w.Grind));
        var needs = new[] { ("ATP", w.NeedAtp), ("ATA", w.NeedAta), ("MST", w.NeedMst) }
            .Where(x => x.Item2 != 0).Select(x => x.Item1 + " " + Value(x.Item2)).ToArray();
        Add("Weapon.Required", needs.Length == 0 ? T("Weapon.NoThreshold") : string.Join(" · ", needs));
        var compatible = GameConstants.Classes.Where(c => w.CanEquip(c) == true).ToArray();
        bool incomplete = GameConstants.Classes.Any(c => w.CanEquip(c) == null);
        var classes = compatible.Length == GameConstants.Classes.Length ? T("Weapon.AllClasses") : string.Join(", ", compatible);
        if (incomplete) classes = classes.Length == 0 ? Unknown : classes + " · " + T("Weapon.Incomplete");
        Add("Weapon.Classes", classes.Length == 0 ? T("Weapon.NoClass") : classes);
        var excluded = GameConstants.Classes.Where(c => EquipmentClasses.Allowed(w.Flags, c) == true && w.CanEquip(c) == false).ToArray();
        if (excluded.Length > 0) Add("Weapon.BelowCap", string.Join(", ", excluded));
        Add("Weapon.Special", SpecialName(w));
        if (w.Id == "004500") Add("Weapon.Notes", T("Weapon.SelfFreeze"));
        if (w.Id == "004501") Add("Weapon.Notes", T("Weapon.Snow"));
        if (w.Id == "001200") Add("Weapon.Notes", T("Weapon.Needle"));
        if (w.Id == "001001") Add("Weapon.Notes", T("Weapon.TrueAgito"));
        if (w.Id == "003300") Add("Weapon.Notes", T("Weapon.Sealed"));
        if (w.Id == "009400") Add("Weapon.Notes", T("Weapon.Beat"));
        foreach (var tech in w.Techniques)
        {
            var name = _catalog.Equipment.Technique(tech.Tech, _french);
            if (name == null) { Add("Weapon.Tech", Unknown); continue; }
            var effect = tech.Pierce ? T("Weapon.Pierce") :
                T(tech.Range ? "Weapon.Range" : "Weapon.Damage") + " +" + tech.Percent + " %";
            Add("Weapon.Tech", name + " · " + effect, !tech.Pierce && tech.Percent > 0 ? "Positive" : null);
        }
        if (item.Description(_french) is string description) Add("Items.Description", description);
    }
}
