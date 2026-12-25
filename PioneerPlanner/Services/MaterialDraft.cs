using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Each budget is independent. A malformed entry must never appear as a real zero.
internal sealed class MaterialDraft
{
    internal int[] Values { get; } = new int[7];
    internal bool[] Parsed { get; } = new bool[7];
    internal int[] Maximum { get; } = new int[7];
    internal int? CommonUsed { get; }
    internal bool IsValid { get; }
    internal bool CanAdd(int i) => Parsed[i] && (i >= 5 || CommonUsed.HasValue) && Values[i] < Maximum[i];
    internal bool CanSubtract(int i) => Parsed[i] && Values[i] > 0;
    internal bool WithinLimit(int i) => Parsed[i] && Values[i] <= Maximum[i];

    internal MaterialDraft(string className, IReadOnlyList<string> text)
    {
        int limit = MaterialInference.CommonLimit(className);
        bool android = MaterialInference.IsAndroid(className);
        for (int i=0; i<7; i++)
        {
            int max = android && i is 1 or 6 ? 0 : i < 5 ? limit : 125;
            Parsed[i] = int.TryParse(text[i],out int value) && value >= 0 && value <= max;
            if (Parsed[i]) Values[i] = value;
            Maximum[i] = max;
        }
        if (Parsed.Take(5).All(x => x))
        {
            CommonUsed = Values.Take(5).Sum();
            for (int i=0; i<5; i++)
                Maximum[i] = Math.Max(0, Maximum[i] - (CommonUsed.Value - Values[i]));
        }
        IsValid = Parsed.All(x => x) && CommonUsed <= limit;
    }

    // Same unequipped stats as the import dialog. Apply display caps after
    // calculating the TP contribution of capped MST. Never cap HP/TP.
    internal static (int Effective,int Excess)[] Preview(Character character, JsonElement natural, JsonElement caps, int[] counts)
    {
        var raw = MaterialInference.SuggestedStats(character,natural,caps,counts);
        return raw.Select((value,i) =>
        {
            int effective = i < 5 ? Math.Min(value,caps.GetProperty(MaterialInference.Keys[i]).GetInt32()) : value;
            return (effective,value-effective);
        }).ToArray();
    }
}
