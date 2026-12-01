using System;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services;

// Level-200 reference values, not hard caps. Direct HP/TP equipment bonuses
// can exceed these values and must never be treated as wasted points.
internal static class CharacterVitalReferences
{
    internal static (int HP, int? TP) ForClass(JsonElement cls)
    {
        string name = cls.GetProperty("class").GetString()!;
        var natural = cls.GetProperty("levels").EnumerateArray()
            .Single(l => l.GetProperty("level").GetInt32() == 200).GetProperty("statsDisplay");
        int hp = natural.GetProperty("HP").GetInt32() + 2 * 125;
        if (MaterialInference.IsAndroid(name)) return (hp, null);
        int mst = cls.GetProperty("maxStatsDisplay").GetProperty("MST").GetInt32();
        int tp = (int)((name.StartsWith("FO", StringComparison.Ordinal) ? 1.5 : 1.0) * (mst + 199)) + 2 * 125;
        return (hp, tp);
    }

    internal static (int HP, int? TP) ForClass(JsonElement classes, string name) =>
        ForClass(classes.EnumerateArray().Single(c => c.GetProperty("class").GetString() == name));
}
