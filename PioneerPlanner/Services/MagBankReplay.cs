using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using static PioneerPlanner.Services.GameConstants;
using static PioneerPlanner.Services.MagPlanner;

namespace PioneerPlanner.Services;

// Replay the same instructions under a second, explicit transfer assumption.
// The original snapshots remain intact, including when a search is cancelled.
internal static class MagBankReplay
{
    internal sealed record Comparison(Result Rounded, int FirstDifference, int Transfers, bool SameGoal);
    internal sealed record Plan(Result Route, Character Owner, Comparison? Comparison, bool Replaced = false, int ExtraFeeds = 0);

    internal static Comparison Compare(Result original, Character owner, JsonElement catalog, JsonElement tables,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!original.Found || original.Steps.Length == 0) throw new ArgumentException("Expected a complete route");
        var steps = original.Steps;
        var previous = steps[0].Feeder ?? owner;
        var state = new MagSimulator { Stats = InitialMagStats(), Synchro = InitialMagSynchro };
        var rounded = new Step[steps.Length];
        int first = 0, transfers = 0;
        int Param(int id, string key) => catalog.GetProperty($"02{id:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        for (int i = 0; i < steps.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var step = steps[i];
            var feeder = step.Feeder ?? owner;
            if (previous != feeder)
            {
                state.Bank();
                transfers++;
            }
            previous = feeder;
            state.Feed(tables[Param(state.Form, "FeedTable")][step.Food], feeder.ClassIndex / 4,
                feeder.Section, feeder.ClassIndex % 2 == 1, f => Param(f, "PhotonBlast"));
            rounded[i] = new(step.Food, state.Copy(), feeder);
            if (first == 0 && (state.Form != step.State.Form || !state.Stats.SequenceEqual(step.State.Stats) ||
                !state.PB.SequenceEqual(step.State.PB) || state.IQ != step.State.IQ || state.Synchro != step.State.Synchro))
                first = i + 1;
        }
        var end = steps[^1].State;
        bool same = state.Form == end.Form && state.PB.SequenceEqual(end.PB) &&
            state.Stats.Select(v => v / StatScale).SequenceEqual(end.Stats.Select(v => v / StatScale));
        return new(new(same, rounded, original.Examined + steps.Length), first, transfers, same);
    }

    internal static Plan Select(Result route, Character owner, JsonElement catalog, JsonElement tables,
        bool useBank, bool preferPrimary, Character primary, int[]? allowed, int mode, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!route.Found || route.Steps.Length == 0 ||
            route.Steps.All(s => (s.Feeder ?? owner) == (route.Steps[0].Feeder ?? owner)))
            return new(route, owner, null);
        var comparison = Compare(route,owner,catalog,tables,token);
        if (!useBank) return new(route, owner, comparison);
        if (comparison.SameGoal && (!preferPrimary || !MagLateTransfer.UsesPrimary(route,primary,route.Steps[^1].State.Form) ||
            MagLateTransfer.UsesPrimary(comparison.Rounded,primary,route.Steps[^1].State.Form)))
            return new(comparison.Rounded, owner, comparison);

        // A stored alternate must keep all four levels, the form, ordered PBs,
        // permitted foods and the primary-owner policy of a successful route.
        var last = route.Steps[^1].State;
        var goal = last.Stats.Select(v => v / StatScale).ToArray();
        bool keepOwner = preferPrimary && MagLateTransfer.UsesPrimary(route,primary,last.Form);
        int examined = comparison.Rounded.Examined;
        // Try one feeding cycle, shortest correction first. No additional
        // character change, no gauge editing and no disallowed item.
        var end = comparison.Rounded.Steps[^1];
        var feeder = end.Feeder ?? owner;
        int Param(int id,string key) => catalog.GetProperty($"02{id:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        var foods = Enumerable.Range(0,FoodIds.Length).Where(f => allowed == null || allowed.Contains(f))
            .OrderBy(f => f != end.Food).ThenBy(f => Prices[f]).ToArray();
        var frontier = new System.Collections.Generic.List<Step[]> { Array.Empty<Step>() };
        for (int depth = 1; depth <= 3 && route.Steps.Length + depth <= 10000; depth++)
        {
            var next = new System.Collections.Generic.List<Step[]>();
            foreach (var prefix in frontier)
            foreach (int food in foods)
            {
                token.ThrowIfCancellationRequested();
                var adjusted = (prefix.Length == 0 ? end : prefix[^1]).State.Copy();
                adjusted.Feed(tables[Param(adjusted.Form,"FeedTable")][food],feeder.ClassIndex/4,
                    feeder.Section,feeder.ClassIndex%2==1,f=>Param(f,"PhotonBlast"));
                examined++;
                if (adjusted.Stats.Where((v,k) => v/StatScale > goal[k]).Any() ||
                    !adjusted.PB.SequenceEqual(last.PB.Take(adjusted.PB.Length))) continue;
                Step[] tail = [..prefix,new Step(food,adjusted,feeder)];
                if (adjusted.Form == last.Form && adjusted.PB.SequenceEqual(last.PB) && adjusted.Level == last.Level)
                {
                    var fixedRoute = new Result(true,[..comparison.Rounded.Steps,..tail],examined);
                    if (keepOwner && !MagLateTransfer.UsesPrimary(fixedRoute,primary,last.Form)) continue;
                    return new(fixedRoute,owner,comparison,ExtraFeeds:depth);
                }
                if (depth < 3) next.Add(tail);
            }
            frontier = next;
        }
        // A delayed evolution changes all subsequent feeding tables. Try
        // one extra item with the same feeder at the first missed milestone.
        var rounded = comparison.Rounded.Steps;
        int split = 0;
        while (split < rounded.Length && rounded[split].State.Form == route.Steps[split].State.Form &&
            rounded[split].State.Level >= route.Steps[split].State.Level &&
            rounded[split].State.PB.SequenceEqual(route.Steps[split].State.PB)) split++;
        // The first level discrepancy can disappear before the rare
        // evolution. Also try the actual rare-evolution feed as a checkpoint.
        int rare = Array.FindIndex(route.Steps,s=>MagRouteAnalysis.IsPermanentRare(s.State.Form));
        foreach (int index in new[]{split,rare}.Distinct())
        {
            if (index < 0 || index >= rounded.Length-1 || rounded.Length >= 10000) continue;
            foreach (int food in foods.OrderBy(f=>f!=rounded[index].Food))
            {
                var instructions = route.Steps.Take(index+1)
                    .Append(route.Steps[index] with { Food=food }).Concat(route.Steps.Skip(index+1)).ToArray();
                var check = Compare(route with { Steps=instructions },owner,catalog,tables,token);
                examined += instructions.Length;
                if (!check.SameGoal || (keepOwner && !MagLateTransfer.UsesPrimary(check.Rounded,primary,last.Form))) continue;
                return new(check.Rounded with { Examined=examined },owner,comparison,ExtraFeeds:1);
            }
        }
        // Once the rare form and its PBs are locked, complete missing levels
        // with the same feeder and the original food restrictions.
        if (MagRouteAnalysis.IsPermanentRare(end.State.Form) && end.State.Form==last.Form &&
            end.State.PB.SequenceEqual(last.PB) && end.State.Level < last.Level &&
            !end.State.Stats.Where((v,k)=>v/StatScale>goal[k]).Any())
        {
            var tail=MagPlanner.Extend(end.State,goal,feeder,catalog,tables,token,allowed,mode,50000);
            examined+=tail.Examined;
            if (tail.Found && rounded.Length+tail.Steps.Length<=10000 && tail.Steps.Length>0)
            {
                var result = new Result(true,[..rounded,..tail.Steps],examined);
                var final = result.Steps[^1].State;
                if (final.Form==last.Form && final.PB.SequenceEqual(last.PB) &&
                    final.Stats.Select(v=>v/StatScale).SequenceEqual(goal) &&
                    (!keepOwner || MagLateTransfer.UsesPrimary(result,primary,last.Form)))
                    return new(result,owner,comparison,ExtraFeeds:tail.Steps.Length);
            }
        }
        var candidates = MagRecipeSelection.MatchingRecipes(last.Form,false,0,goal,
            keepOwner ? Array.Empty<int>() : last.PB,true,allowed);
        foreach (var recipe in MagRecipeSelection.Ordered(candidates,mode))
        {
            token.ThrowIfCancellationRequested();
            var candidate = keepOwner ? MagLateTransfer.Replay(recipe,catalog,tables,primary,true,last.PB,token)
                : MagRecipeSelection.ReplayExact(recipe,catalog,tables);
            examined += candidate.Examined;
            if (!candidate.Found || !candidate.Steps[^1].State.PB.SequenceEqual(last.PB) ||
                (keepOwner && !MagLateTransfer.UsesPrimary(candidate,primary,last.Form))) continue;
            var ch = candidate.Steps[0].Feeder ?? owner;
            var check = Compare(candidate,ch,catalog,tables,token);
            examined += candidate.Steps.Length;
            if (check.SameGoal && (!keepOwner || MagLateTransfer.UsesPrimary(check.Rounded,primary,last.Form))) return new(check.Rounded with { Examined = examined }, ch, check, true);
        }
        return new(new(false,[],examined),owner,comparison);
    }
}
