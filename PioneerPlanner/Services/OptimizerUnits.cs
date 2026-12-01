using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

internal static class OptimizerUnits
{
    // Use the same catalog stat codes as the character sheet. Special effects and
    // +/- variants are not simulated; unknown IDs must not silently become free slots.
    internal static IReadOnlyDictionary<string, OptimizerUnit> Load(JsonElement items, string language)
    {
        var units = new Dictionary<string, OptimizerUnit>(StringComparer.Ordinal);
        foreach (var item in items.EnumerateObject())
        {
            var value = item.Value;
            if (value.GetProperty("category").GetString() != "unit") continue;
            var names = value.GetProperty("name");
            string? name = names.TryGetProperty(language, out var localized) ? localized.GetString() : null;
            if (string.IsNullOrWhiteSpace(name) || name == "????") name = names.GetProperty("en").GetString();
            if (string.IsNullOrWhiteSpace(name) || name == "????") continue;
            var parameters = value.GetProperty("parameters");
            units.Add(item.Name, new(item.Name, name, parameters.GetProperty("Stat").GetInt32(), parameters.GetProperty("StatAmount").GetInt32()));
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string, OptimizerUnit>(units);
    }

    internal static IReadOnlyList<UnitProjection> Project(OptimizerConstraints c, JsonElement classes,
        IReadOnlyDictionary<string, OptimizerUnit> units, OptimizerMag? mag = null)
    {
        if (c.UnitSlots.Count != 4) throw new ArgumentException("Exactly four unit slots required.");
        bool android = MaterialInference.IsAndroid(c.Request.Profile.ClassName);
        var bonuses = new Dictionary<string, double>();
        void Add(string stat, double amount)
        {
            if (android && (stat is "MST" or "TP")) return;
            bonuses[stat] = bonuses.GetValueOrDefault(stat) + amount;
        }
        string[] direct = { "ATP", "MST", "ATA", "EVP", "HP", "TP", "DFP", "LCK" };
        foreach (var id in c.UnitSlots)
        {
            // null = not yet resolved by search, empty = reserved/free.
            if (string.IsNullOrEmpty(id)) continue;
            if (!units.TryGetValue(id, out var unit)) throw new ArgumentException("Unknown unit: " + id);
            if (unit.Stat >= 0 && unit.Stat < direct.Length) Add(direct[unit.Stat], unit.Amount);
            else if (unit.Stat == 8)
            {
                foreach (var stat in new[] { "ATP", "DFP", "MST", "EVP", "LCK" }) Add(stat, unit.Amount);
                Add("ATA", unit.Amount / 10.0);
            }
        }
        var magRows = OptimizerMags.Project(c, classes, mag);
        var rows = new List<UnitProjection>(8);
        foreach (var r in magRows.Where(r => r.Stat != "TP"))
        {
            double bonus = bonuses.GetValueOrDefault(r.Stat);
            double raw = r.Raw + bonus;
            double effective = r.Cap.HasValue ? Math.Min(r.Cap.Value, raw) : raw;
            rows.Add(new(r.Stat, r.Natural, r.ConsumedBonus, r.PlannedBonus, r.MagBonus, bonus, raw, effective, r.Cap, raw - effective));
        }
        var tp = magRows.Single(r => r.Stat == "TP");
        double factor = c.Request.Profile.ClassName.StartsWith("FO", StringComparison.Ordinal) ? 1.5 : 1.0;
        int Tp(double mst) => android ? 0 : (int)(factor * (mst + c.Request.TargetLevel - 1));
        double tpBonus = bonuses.GetValueOrDefault("TP") + Tp(rows.Single(r => r.Stat == "MST").Effective) - Tp(magRows.Single(r => r.Stat == "MST").Effective);
        rows.Add(new("TP", tp.Natural, tp.ConsumedBonus, tp.PlannedBonus, tp.MagBonus, tpBonus,
            tp.Raw + tpBonus, tp.Effective + tpBonus, null, 0));
        return rows.AsReadOnly();
    }
}
