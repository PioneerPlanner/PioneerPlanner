using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using static PioneerPlanner.Services.GameConstants;

namespace PioneerPlanner.Services;

internal static class MagPrefixSearch
{
    // At level 100 each side must contain exactly 50 points. Project each
    // pair separately, respecting both the starting DEF and every final cap.
    internal static IEnumerable<int[]> Balanced(int[] goal, int target, MagPlanner.Character owner, bool transfers)
    {
        if (goal.Length != 4 || goal.Any(v => v < 0 || v > MaxMagLevel) ||
            goal[0] < InitialMagLevel || goal.Sum() is < RareEvolutionLevel or > MaxMagLevel) yield break;
        var sections = MagPlanner.Candidates(target)
            .Where(c => transfers || c == owner).OrderBy(c => c != owner)
            .Select(c => c.Section % 3).Distinct();
        const int half = RareEvolutionLevel / 2;
        foreach (int group in sections)
        {
            int pair = group == 0 ? 2 : group == 1 ? 3 : 1;
            int a = pair == 1 ? 2 : 1, b = 6 - pair - a;
            int low = Math.Max(InitialMagLevel, half - goal[pair]), high = Math.Min(half, goal[0]);
            int min = Math.Max(0, half - goal[b]), max = Math.Min(half, goal[a]);
            if (low > high || min > max) continue;
            int def = Math.Clamp(half * goal[0] / (goal[0] + goal[pair]), low, high);
            int other = Math.Clamp(half * goal[a] / (goal[a] + goal[b]), min, max);
            var result = new int[4];
            result[0] = def; result[pair] = half - def;
            result[a] = other; result[b] = half - other;
            yield return result;
        }
    }

    // Try all switch positions near the longest legal first run. A beam may
    // skip a position between levels, especially with a restricted food list.
    internal static MagPlanner.Result TwoRuns(JsonElement catalog, JsonElement tables, int[] goal, int[] wanted,
        MagPlanner.Character owner, int target, bool transfers, int[]? allowed, CancellationToken token)
    {
        int examined = 0;
        var foods = Enumerable.Range(0, FoodIds.Length).Where(f => allowed == null || allowed.Contains(f)).ToArray();
        int perFood = Math.Min(75000,330000 / Math.Max(1,foods.Length));
        // A one-food suffix cannot fill a missing stat if no table gives
        // a positive delta for that stat. This bound also holds across forms.
        var gains = new bool[FoodIds.Length,4];
        foreach (int food in foods)
            for (int k=0;k<4;k++)
                gains[food,k] = tables.EnumerateArray().Any(t=>t[food].GetProperty(StatKeys[k]).GetInt32()>0);
        bool Advance(MagSimulator state, int food)
        {
            token.ThrowIfCancellationRequested();
            examined++;
            var s = state.Stats;
            var old = (s[0],s[1],s[2],s[3],state.Form);
            MagLateTransfer.Feed(state,food,target,owner,transfers,catalog,tables);
            if (old == (s[0],s[1],s[2],s[3],state.Form)) return false;
            for (int k=0;k<4;k++) if (s[k]/StatScale > goal[k]) return false;
            return true;
        }
        foreach (int first in foods)
        {
            int stop = examined + perFood;
            var head = new MagSimulator { Stats=InitialMagStats(), Synchro=InitialMagSynchro };
            var points = new List<MagSimulator>();
            while (points.Count < 2499 && Advance(head,first) && head.Level < RareEvolutionLevel)
                points.Add(head.Copy());
            for (int n=points.Count;n>0 && examined<stop;n--)
            foreach (int second in foods)
            {
                if (first == second || examined >= stop) continue;
                bool possible = true;
                for (int k=0;k<4;k++)
                    if (points[n-1].Stats[k]/StatScale < goal[k] && !gains[second,k]) possible = false;
                if (!possible) continue;
                var state = points[n-1].Copy();
                for (int m=1;m<=2500-n && examined<stop;m++)
                {
                    if (!Advance(state,second)) break;
                    if (state.Level < RareEvolutionLevel) continue;
                    if (state.Form == target && wanted.All(state.PB.Contains))
                    {
                        var recipe = new Models.MagRecipe("generated",target,goal,state.PB,
                            [new(first,n,owner.ClassIndex,owner.Section),new(second,m,owner.ClassIndex,owner.Section)]);
                        var replay = MagLateTransfer.Replay(recipe,catalog,tables,owner,transfers,wanted,token);
                        return replay with { Examined = examined + replay.Examined };
                    }
                    break;
                }
            }
        }
        return new(false,[],examined);
    }
}
