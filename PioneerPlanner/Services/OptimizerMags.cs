using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

internal static class OptimizerMags
{
    internal static OptimizerMag Saved(OptimizerProfile p) => new(p.MagDef, p.MagPow, p.MagDex, p.MagMind);
    internal static long Level(OptimizerMag mag) => (long)mag.Def + mag.Pow + mag.Dex + mag.Mind;
    internal static bool IsValid(OptimizerMag mag) => mag.Def >= GameConstants.InitialMagLevel &&
        mag.Pow >= 0 && mag.Dex >= 0 && mag.Mind >= 0 && Level(mag) <= GameConstants.MaxMagLevel;

    // A feeding route starts with a new level-5 Mag. Never offer it for a locked Mag.
    internal static bool CanPlanNew(OptimizerConstraints constraints, OptimizerMag mag) =>
        !constraints.KeepMag && IsValid(mag) && Level(mag) == GameConstants.MaxMagLevel;

    // A null candidate means no Mag bonus in the unlocked preview, not a final build.
    // A locked Mag cannot be replaced by a candidate from the future search engine.
    internal static OptimizerMag? Resolve(OptimizerConstraints c, OptimizerMag? candidate = null)
    {
        var mag = c.KeepMag ? Saved(c.Request.Profile) : candidate;
        if (c.KeepMag && candidate != null && candidate != mag)
            throw new ArgumentException("The saved Mag is locked.");
        if (mag != null && !IsValid(mag)) throw new ArgumentException("Invalid Mag allocation.");
        return mag;
    }

    internal static IReadOnlyList<MagProjection> Project(OptimizerConstraints c, JsonElement classes, OptimizerMag? candidate = null)
    {
        var materialRows = OptimizerMaterials.Project(c, classes);
        var mag = Resolve(c, candidate);
        bool android = MaterialInference.IsAndroid(c.Request.Profile.ClassName);
        double Bonus(string stat) => mag == null ? 0 : stat switch
        {
            "ATP" => 2 * mag.Pow,
            "DFP" => mag.Def,
            "MST" => android ? 0 : 2 * mag.Mind,
            "ATA" => mag.Dex / 2.0,
            _ => 0
        };
        var result = new List<MagProjection>(8);
        foreach (var row in materialRows.Where(r => r.Stat != "TP"))
        {
            double bonus = Bonus(row.Stat);
            double raw = row.Raw + bonus;
            double effective = row.Cap.HasValue ? Math.Min(row.Cap.Value, raw) : raw;
            result.Add(new(row.Stat, row.Natural, row.ConsumedBonus, row.PlannedBonus, bonus, raw, effective, row.Cap, raw - effective));
        }
        var tp = materialRows.Single(r => r.Stat == "TP");
        var mst = materialRows.Single(r => r.Stat == "MST");
        double mstWithMag = result.Single(r => r.Stat == "MST").Effective;
        double factor = c.Request.Profile.ClassName.StartsWith("FO", StringComparison.Ordinal) ? 1.5 : 1.0;
        int Tp(double value) => android ? 0 : (int)(factor * (value + c.Request.TargetLevel - 1));
        int tpBonus = Tp(mstWithMag) - Tp(mst.Effective);
        result.Add(new("TP", tp.Natural, tp.ConsumedBonus, tp.PlannedBonus, tpBonus,
            tp.Raw + tpBonus, tp.Effective + tpBonus, null, 0));
        return result.AsReadOnly();
    }
}
