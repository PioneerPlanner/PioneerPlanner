using static PioneerPlanner.Services.GameConstants;
using System;
using System.Linq;
using System.Collections.Generic;
using PioneerPlanner.Models;
using System.Text.Json;
using System.Threading;

namespace PioneerPlanner.Services;

public static class MagRecipeSelection
{
    public static IEnumerable<MagRecipe> MatchingRecipes(int target, bool full, int profile,
    int[]? goal, int[] wanted, bool transfers, int[]? allowed)
    {
        string orientation = profile == 1 ? "techniques" : profile == 2 ? "hybrid" : "physical";
        return MagRecipeService.Load().Recipes.Where(r => (target < 0 || r.TargetForm == target) &&
        (goal != null ? r.FinalStats.SequenceEqual(goal) :
        r.Id.Contains("-" + orientation + "-", StringComparison.Ordinal) && r.FinalStats.Sum() == (full ? MaxMagLevel : RareEvolutionLevel)) &&
        wanted.All(r.PhotonBlasts.Contains) && r.Steps.Length > 0 &&
        (allowed == null || r.Steps.All(s => allowed.Contains(s.Food))) &&
        (transfers || r.Steps.Select(s => (s.ClassIndex, s.Section)).Distinct().Count() == 1));
    }

    public static MagPlanner.Result ReplayExact(MagRecipe recipe, JsonElement catalog, JsonElement tables)
    {
        try
        {
            var result = MagRecipeValidator.Replay(recipe, catalog, tables);
            var last = result.Steps.LastOrDefault()?.State;
            if (result.Found && last != null && last.Form == recipe.TargetForm &&
            last.Level == recipe.FinalStats.Sum() &&
            last.Stats.Select(v => v / StatScale).SequenceEqual(recipe.FinalStats) &&
            recipe.PhotonBlasts.All(last.PB.Contains)) return result;
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (KeyNotFoundException)
        {
        }
        return new MagPlanner.Result(false, Array.Empty<MagPlanner.Step>(), 0);
    }

    // Balance feeding time, purchase cost and restocking rather than preferring
    // expensive food or long uninterrupted runs regardless of their actual cost.
    private static long PracticalScore(MagRecipe r) => r.Steps.Sum(s => s.Quantity * MagRareTail.FoodScore(s.Food)) +
        2500L * r.Steps.Zip(r.Steps.Skip(1), (a,b)=>a.Food!=b.Food?1:0).Sum();
    private static IOrderedEnumerable<MagRecipe> PracticalOrder(IEnumerable<MagRecipe> recipes) =>
    recipes.OrderBy(PracticalScore).ThenBy(r => r.Steps.Zip(r.Steps.Skip(1),
    (a, b) => a.ClassIndex != b.ClassIndex || a.Section != b.Section ? 1 : 0).Sum())
    .ThenBy(r => r.Steps.Sum(s => s.Quantity)).ThenByDescending(r => TransferTiming(r));

    internal static IOrderedEnumerable<MagRecipe> Ordered(IEnumerable<MagRecipe> recipes, int mode) =>
        mode == 2 ? recipes.OrderBy(r => r.Steps.Sum(s => s.Quantity)).ThenBy(PracticalScore) :
        mode == 1 ? recipes.OrderBy(r => r.Steps.Sum(s => s.Quantity * MagPlanner.Prices[s.Food])) :
        PracticalOrder(recipes);

    private static long TransferTiming(MagRecipe r)
    {
        long position = 0, total = 0;
        for (int i = 0; i < r.Steps.Length; i++)
        {
            if (i > 0 && (r.Steps[i-1].ClassIndex != r.Steps[i].ClassIndex ||
            r.Steps[i-1].Section != r.Steps[i].Section)) total += position;
            position += r.Steps[i].Quantity;
        }
        return total;
    }

    // A free target accepts natural evolutions, not only Episode II rares.
    public static int[] FreeGoal(bool full, int profile) => profile == 1
    ? new[] { 5, 0, 45, full?150:50 }
    : profile == 2 ? new[] { 5, full?95:45, 5, full?95:45 }
    : new[] { 5, full?150:50, 45, 0 };

    // A stored food sequence may also work for a different owner. Replay it with
    // the selected owner, without trusting the original form or PB metadata.
    public static MagPlanner.Result ReplayFreeForOwner(MagRecipe recipe, JsonElement catalog, JsonElement tables,
    MagPlanner.Character owner, CancellationToken token = default)
    {
        var state = new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
        var steps = new List<MagPlanner.Step>();
        int Param(int form, string key) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        foreach (var run in recipe.Steps)
        {
            for (int i = 0; i<run.Quantity; i++)
            {
                token.ThrowIfCancellationRequested();
                if (steps.Count >= 10000)
                    return new(false, Array.Empty<MagPlanner.Step>(), steps.Count);
                state.Feed(tables[Param(state.Form, "FeedTable")][run.Food], owner.ClassIndex/4, owner.Section, owner.ClassIndex%2 == 1, f => Param(f, "PhotonBlast"));
                if (state.Stats.Where((v, k) => v / StatScale>recipe.FinalStats[k]).Any())
                    return new(false, Array.Empty<MagPlanner.Step>(), steps.Count+1);
                steps.Add(new(run.Food, state.Copy(), owner));
            }
        }
        return state.Stats.Select(v => v / StatScale).SequenceEqual(recipe.FinalStats) && steps.Count>0
        ? new(true, steps.ToArray(), steps.Count) : new(false, Array.Empty<MagPlanner.Step>(), steps.Count);
    }

    public static (MagPlanner.Result, MagPlanner.Character) FindFree(JsonElement catalog, JsonElement tables,
    int[] goal, int[] wanted, MagPlanner.Character owner, int[]? allowed, int mode, CancellationToken token)
    {
        int examined = 0;
        // Original PB metadata may differ when the owner changes; check replayed PBs.
        foreach (var recipe in Ordered(MatchingRecipes(-1, false, 0, goal, Array.Empty<int>(), true, allowed), mode))
        {
            token.ThrowIfCancellationRequested();
            var result = ReplayFreeForOwner(recipe, catalog, tables, owner, token);
            examined += result.Examined;
            if (result.Found && wanted.All(result.Steps[^1].State.PB.Contains))
                return (result with { Examined = examined }, owner);
        }
        var search = MagFreePlanner.Find(catalog, tables, goal, wanted, owner, allowed, mode, token);
        return (search.Item1 with { Examined = search.Item1.Examined+examined }, owner);
    }

    public static (MagPlanner.Result, MagPlanner.Character) FindAdvanced(JsonElement catalog, JsonElement tables,
    int target, int[] goal, int[] wanted, bool transfers, int[]? allowed, int mode, CancellationToken token)
    {
        foreach (var recipe in Ordered(MatchingRecipes(target, false, 0, goal, wanted, transfers, allowed), mode))
        {
            token.ThrowIfCancellationRequested();
            var result = ReplayExact(recipe, catalog, tables);
            if (result.Found)
                return (result, new MagPlanner.Character(recipe.Steps[0].ClassIndex, recipe.Steps[0].Section));
        }
        int examined = 0;
        var recipes = MagRecipeService.Load().Recipes.Where(r => r.TargetForm == target && r.Steps.Length > 0 &&
        (allowed == null || r.Steps.All(s => allowed.Contains(s.Food))) &&
        (transfers || r.Steps.Select(s => (s.ClassIndex, s.Section)).Distinct().Count() == 1)).ToArray();
        // Compare complete routes, including the transition from prefix to tail.
        MagPlanner.Step[]? best = null;
        MagPlanner.Character? bestOwner = null;
        int Changes(MagPlanner.Step[] steps) => steps.Zip(steps.Skip(1),
        (a, b) => a.Food != b.Food ? 1 : 0).Sum();
        void Consider(MagPlanner.Step[] steps, MagPlanner.Character owner)
        {
            if (steps.Length == 0 || steps[^1].State.Form != target ||
            !steps[^1].State.Stats.Select(v => v / StatScale).SequenceEqual(goal) ||
            !wanted.All(steps[^1].State.PB.Contains)) return;
            if (best == null || MagRareTail.Score(steps,mode) < MagRareTail.Score(best,mode))
            {
                best = steps;
                bestOwner = owner;
            }
        }
        void ExtendPrefix(MagPlanner.Result prefix, MagPlanner.Character first)
        {
            if (!prefix.Found || prefix.Steps.Length == 0)
                return;
            var last = prefix.Steps[^1];
            if (last.State.Form != target || !wanted.All(last.State.PB.Contains))
                return;
            if (last.State.Stats.Select(v => v / StatScale).SequenceEqual(goal))
            {
                Consider(prefix.Steps, first);
                return;
            }
            var tail = MagPlanner.Extend(last.State, goal, last.Feeder ?? first,
            catalog, tables, token, allowed, mode, 100000);
            examined += tail.Examined;
            if (tail.Found) Consider(prefix.Steps.Concat(tail.Steps).ToArray(), first);
        }
        var seeds = recipes.Where(r => r.FinalStats.Sum() == RareEvolutionLevel && wanted.All(r.PhotonBlasts.Contains) &&
        r.FinalStats.Select((v, i) => v <= goal[i]).All(x => x))
        .OrderBy(r => r.FinalStats.Select((v, i) => Math.Abs(v-goal[i]*0.5)).Sum())
        .ThenBy(r => r.Steps.Sum(s => s.Quantity));
        foreach (var recipe in seeds.Take(8))
        {
            token.ThrowIfCancellationRequested();
            ExtendPrefix(ReplayExact(recipe, catalog, tables),
            new MagPlanner.Character(recipe.Steps[0].ClassIndex, recipe.Steps[0].Section));
        }
        // Generate new balanced level-100 goals, rather than forcing every build
        // to begin with the minimal-DEF recipes. Bound the extra work explicitly.
        if (goal.Sum() > RareEvolutionLevel && (best == null || Changes(best) > 12))
        {
            var owners = MagPlanner.Candidates(target)
            .GroupBy(c => (c.ClassIndex / 4, c.ClassIndex % 2, c.Section % 3))
            .Select(g => g.First()).Take(4).ToArray();
            var candidates = (from ch in owners
            from def in Enumerable.Range(5, Math.Max(0, Math.Min(50, goal[0])-4))
            from pow in Enumerable.Range(0, Math.Min(RareEvolutionLevel-def, goal[1])+1)
            from dex in Enumerable.Range(0, Math.Min(RareEvolutionLevel-def-pow, goal[2])+1)
            let mind = RareEvolutionLevel-def-pow-dex
            where mind <= goal[3]
            let stats = new[] { def, pow, dex, mind }
            where MagEvolutionRules.Balance(ch.Section, stats) == 0
            orderby stats.Select((v, i) => Math.Abs(v-goal[i]*0.5)).Sum(), def descending
            select (Owner:ch, Stats:stats)).ToArray();
            foreach (var candidate in candidates.GroupBy(x => x.Stats[0]).Select(g => g.First()).Take(4))
            {
                token.ThrowIfCancellationRequested();
                var ch = candidate.Owner;
                var prefix = MagPlanner.Search(catalog, tables, target, candidate.Stats,
                ch.ClassIndex/4, ch.Section, ch.ClassIndex%2 == 1, token, width:100,
                wanted:wanted, allowed:allowed, mode:mode, transfers:transfers && wanted.Length>0, budget:120000);
                examined += prefix.Examined;
                ExtendPrefix(prefix, ch);
                if (best != null && Changes(best) <= 8)
                    break;
            }
        }
        if (best != null && bestOwner != null)
        return (new MagPlanner.Result(true, best, examined), bestOwner);
        foreach (var ch in MagPlanner.Candidates(target).GroupBy(c => (c.ClassIndex / 4, c.ClassIndex % 2, c.Section % 6)).Select(g => g.First()).Take(8))
        {
            token.ThrowIfCancellationRequested();
            if (goal.Sum() == RareEvolutionLevel)
            {
                if (MagEvolutionRules.Balance(ch.Section,goal) != 0) continue;
                var runs = MagFreePlanner.FindRarePrefix(catalog,tables,goal,wanted,ch,target,false,allowed,token);
                examined += runs.Examined;
                if (runs.Found) return (runs with { Examined = examined }, ch);
            }
            var result = MagPlanner.Search(catalog, tables, target, goal, ch.ClassIndex/4, ch.Section, ch.ClassIndex%2 == 1, token, width:100, wanted:wanted, allowed:allowed, mode:mode, transfers:transfers, budget:150000);
            examined += result.Examined;
            if (result.Found && result.Steps.Length > 0 && result.Steps[^1].State.Form == target && result.Steps[^1].State.Stats.Select(v => v / StatScale).SequenceEqual(goal) && wanted.All(result.Steps[^1].State.PB.Contains))
                return (result with { Examined = examined }, ch);
        }
        return (new MagPlanner.Result(false, Array.Empty<MagPlanner.Step>(), examined), new MagPlanner.Character(0, 0));
    }

    public static (MagPlanner.Result, MagPlanner.Character) Find(JsonElement catalog, JsonElement tables,
    int target, bool full, int profile, int[] wanted, bool transfers, int[]? allowed, int mode, CancellationToken token)
    {
        var candidates = MatchingRecipes(target, full, profile, null, wanted, transfers, allowed);
        candidates = Ordered(candidates, mode);
        foreach (var recipe in candidates)
        {
            token.ThrowIfCancellationRequested();
            var result = ReplayExact(recipe, catalog, tables);
            if (result.Found)
            {
                var first = recipe.Steps[0];
                return (result, new MagPlanner.Character(first.ClassIndex, first.Section));
            }
        }
        return (new MagPlanner.Result(false, Array.Empty<MagPlanner.Step>(), 0), new MagPlanner.Character(0, 0));
    }
}
