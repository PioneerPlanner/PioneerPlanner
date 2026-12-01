using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Conditional milestones: assume all proposed materials, the complete Mag and
// selected units are already available. No feeding or acquisition calendar.
internal static class OptimizerProgression
{
    // A viewing level is not a new optimization request. The final allocation stays fixed.
    internal static OptimizerRequest SearchRequest(OptimizerRequest viewing, bool shortTerm)
    {
        if (OptimizerSetup.Validate(viewing) != OptimizerInputError.None)
            throw new ArgumentException("Invalid viewing request.");
        return viewing with { TargetLevel = shortTerm ? viewing.TargetLevel : 200 };
    }

    internal static IReadOnlyList<UnitProjection> ProjectAtLevel(OptimizerConstraints c, OptimizerBuild build,
        int level, JsonElement classes, IReadOnlyDictionary<string, OptimizerUnit> units)
    {
        var request = c.Request with { TargetLevel = level };
        if (OptimizerSetup.Validate(request) != OptimizerInputError.None)
            throw new ArgumentException("Invalid viewing level.");
        return OptimizerUnits.Project(c with { Request = request, Additional = build.Additional,
            UnitSlots = build.UnitSlots }, classes, units, build.Mag);
    }

    // Only the excess attributable to the proposed additional common materials,
    // with the proposed Mag and units kept. This is not a claim that gear cannot change.
    internal static int RedundantMaterialsAt200(OptimizerConstraints c, OptimizerBuild build,
        JsonElement classes, IReadOnlyDictionary<string, OptimizerUnit> units)
    {
        var rows = ProjectAtLevel(c, build, 200, classes, units);
        return rows.Where(r => r.Stat is "ATP" or "DFP" or "MST" or "EVP" or "LCK")
            .Sum(r => Math.Min(r.PlannedBonus / 2, (int)Math.Floor(r.Excess / 2)));
    }

    internal sealed record Milestone(string Stat, int? WithUnits, int? WithoutUnits);

    internal static IReadOnlyList<Milestone> Calculate(OptimizerRequest request, OptimizerBuild build, JsonElement classes)
    {
        if (OptimizerSetup.Validate(request) != OptimizerInputError.None)
            throw new ArgumentException("Invalid progression request.");
        var cls = classes.EnumerateArray().Single(x => x.GetProperty("class").GetString() == request.Profile.ClassName);
        var levels = cls.GetProperty("levels").EnumerateArray()
            .Where(x => x.GetProperty("level").GetInt32() >= request.Profile.Level && x.GetProperty("level").GetInt32() <= request.TargetLevel)
            .OrderBy(x => x.GetProperty("level").GetInt32()).ToArray();
        var result = new List<Milestone>();
        foreach (var row in build.Rows.Where(r => r.Cap > 0))
        {
            int? First(double bonus)
            {
                foreach (var level in levels)
                {
                    var natural = level.GetProperty("statsDisplay").GetProperty(row.Stat).GetInt32();
                    if (natural + bonus >= row.Cap!.Value) return level.GetProperty("level").GetInt32();
                }
                return null;
            }
            double permanentAndMag = row.ConsumedBonus + row.PlannedBonus + row.MagBonus;
            result.Add(new(row.Stat, First(permanentAndMag + row.UnitBonus), First(permanentAndMag)));
        }
        return result.AsReadOnly();
    }
}
