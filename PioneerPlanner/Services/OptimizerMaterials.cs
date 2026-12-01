using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

internal static class OptimizerMaterials
{
    internal const string GodAbility = "010320";
    internal const string GodBattle = "010341";
    internal static IReadOnlyList<string?> DefaultSlots(OptimizerMode mode) => Array.AsReadOnly(mode switch
    {
        OptimizerMode.Standard => new string?[] { GodAbility, GodAbility, GodBattle, "" },
        OptimizerMode.MaxStats => new string?[] { null, null, null, null },
        _ => new string?[] { "", "", "", "" }
    });
    internal static MaterialAllocation Consumed(OptimizerProfile p) => new(p.PowerMaterials,
        p.DefenseMaterials, p.MindMaterials, p.EvadeMaterials, p.LuckMaterials, p.HpMaterials, p.TpMaterials);

    private static long Common(MaterialAllocation a) => (long)a.Power + a.Defense + a.Mind + a.Evade + a.Luck;
    private static bool Valid(MaterialAllocation a, bool android) =>
        a.Power >= 0 && a.Defense >= 0 && a.Mind >= 0 && a.Evade >= 0 && a.Luck >= 0 && a.HP >= 0 && a.TP >= 0 &&
        (!android || (a.Mind == 0 && a.TP == 0));

    // Validate without clamping or redistributing any already consumed materials.
    internal static bool TryBudget(OptimizerProfile p, MaterialAllocation additional, out MaterialBudget? budget)
    {
        budget = null;
        if (!GameConstants.Classes.Contains(p.ClassName)) return false;
        var used = Consumed(p);
        bool android = MaterialInference.IsAndroid(p.ClassName);
        int limit = MaterialInference.CommonLimit(p.ClassName);
        if (!Valid(used, android) || !Valid(additional, android)) return false;
        long common = Common(used) + Common(additional);
        long hp = (long)used.HP + additional.HP, tp = (long)used.TP + additional.TP;
        if (common > limit || hp > 125 || tp > (android ? 0 : 125)) return false;
        budget = new(limit, (int)common, limit - (int)common, 125 - (int)hp, android ? 0 : 125 - (int)tp);
        return true;
    }

    // Material-only projection at target level, including the indirect MST contribution to TP.
    // ATA uses the provisional integer display baseline; no MAG or unit bonus is applied.
    internal static IReadOnlyList<MaterialProjection> Project(OptimizerConstraints c, JsonElement classes)
    {
        if (OptimizerSetup.Validate(c.Request) != OptimizerInputError.None ||
            !TryBudget(c.Request.Profile, c.Additional, out _)) throw new ArgumentException("Invalid material budget or profile.");
        var cls = classes.EnumerateArray().Single(x => x.GetProperty("class").GetString() == c.Request.Profile.ClassName);
        var natural = cls.GetProperty("levels").EnumerateArray().Single(x => x.GetProperty("level").GetInt32() == c.Request.TargetLevel).GetProperty("statsDisplay");
        var caps = cls.GetProperty("maxStatsDisplay");
        var used = Consumed(c.Request.Profile); var add = c.Additional;
        string[] keys = { "ATP", "DFP", "MST", "ATA", "EVP", "LCK", "HP" };
        int[] old = { used.Power, used.Defense, used.Mind, 0, used.Evade, used.Luck, used.HP };
        int[] next = { add.Power, add.Defense, add.Mind, 0, add.Evade, add.Luck, add.HP };
        var result = new List<MaterialProjection>();
        for (int i = 0; i < keys.Length; i++)
        {
            int n = natural.GetProperty(keys[i]).GetInt32();
            int? cap = caps.TryGetProperty(keys[i], out var value) ? value.GetInt32() : null;
            int raw = n + 2 * old[i] + 2 * next[i];
            int effective = cap.HasValue ? Math.Min(cap.Value, raw) : raw;
            result.Add(new(keys[i], n, 2 * old[i], 2 * next[i], raw, effective, cap, raw - effective));
        }
        bool android = MaterialInference.IsAndroid(c.Request.Profile.ClassName);
        int baseTp = natural.GetProperty("TP").GetInt32();
        int baseMst = natural.GetProperty("MST").GetInt32();
        int mstCap = caps.GetProperty("MST").GetInt32();
        int level = c.Request.TargetLevel;
        int Tp(int mst) => android ? 0 : (int)((c.Request.Profile.ClassName.StartsWith("FO", StringComparison.Ordinal) ? 1.5 : 1.0) * (mst + level - 1));
        int consumedTp = Tp(Math.Min(mstCap, baseMst + 2 * used.Mind)) + 2 * used.TP;
        int totalTp = Tp(Math.Min(mstCap, baseMst + 2 * (used.Mind + add.Mind))) + 2 * (used.TP + add.TP);
        result.Add(new("TP", baseTp, consumedTp - baseTp, totalTp - consumedTp, totalTp, totalTp, null, 0));
        return result.AsReadOnly();
    }
}
