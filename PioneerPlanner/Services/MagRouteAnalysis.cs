using System.Linq;
using static PioneerPlanner.Services.GameConstants;

namespace PioneerPlanner.Services;

/// <summary>Checks and summarizes a completed route without accessing the UI.</summary>
internal static class MagRouteAnalysis
{
    internal sealed record Summary(int Transfers, int ItemChanges, int BaseCost, (int Food, int Count)[] Shopping);

    internal static bool IsPermanentRare(int form) => form >= FirstRareForm && form <= LastRareForm;

    internal static bool IsMilestone(int start, int end) =>
        EvolutionMilestones.Any(level => start < level && end >= level);

    internal static bool Matches(MagPlanner.Result result, MagPlanner.Character owner,
        MagPlanner.Character chosenOwner, int target, bool free, bool manual, bool extend,
        int[] goal, int[] wanted)
    {
        var finalState = result.Steps.LastOrDefault()?.State;
        return result.Found && finalState != null && (free || finalState.Form == target) &&
            (!free || (owner == chosenOwner && result.Steps.All(step => (step.Feeder ?? owner) == chosenOwner))) &&
            wanted.All(finalState.PB.Contains) &&
            (manual || free ? finalState.Stats.Select(v => v / StatScale).SequenceEqual(goal) :
                finalState.Level == (extend ? MaxMagLevel : RareEvolutionLevel));
    }

    internal static Summary Summarize(MagPlanner.Result result, MagPlanner.Character owner)
    {
        int transfers = 0, switches = 0;
        for (int k = 1; k < result.Steps.Length; k++)
        {
            var previous = result.Steps[k - 1];
            var current = result.Steps[k];
            if (!IsPermanentRare(previous.State.Form) && (current.Feeder ?? owner) != (previous.Feeder ?? owner))
                transfers++;
            if (current.Food != previous.Food)
                switches++;
        }
        int cost = result.Steps.Sum(x => MagPlanner.Prices[x.Food]);
        var shopping = result.Steps.GroupBy(x => x.Food).Select(g => (Food: g.Key, Count: g.Count())).ToArray();
        return new Summary(transfers, switches, cost, shopping);
    }
}
