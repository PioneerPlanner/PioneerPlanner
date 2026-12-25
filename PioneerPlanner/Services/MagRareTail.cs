using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using static PioneerPlanner.Services.GameConstants;

namespace PioneerPlanner.Services;

// A practical score in meseta-equivalent units, not an actual shopping cost.
// A feed costs time; basic items incur an additional restocking penalty.
// Premium items already incur their real high price, plus an availability penalty.
internal static class MagRareTail
{
    internal static bool Basic(int f) => f is 0 or 3;
    internal static bool Premium(int f) => f is 2 or 5 or 10;
    internal static long FoodScore(int f) => 500L + MagPlanner.Prices[f] + (Basic(f)?500:0) + (Premium(f)?500:0);
    internal static long Score(IEnumerable<MagPlanner.Step> steps, int mode = 0)
    {
        long total=0; int previous=-1;
        foreach(var s in steps)
        {
            total += mode==1 ? MagPlanner.Prices[s.Food] : mode==2 ? 1 : FoodScore(s.Food)+(previous>=0 && previous!=s.Food?2500:0);
            previous=s.Food;
        }
        return total;
    }
    // Even a few expensive items can be unnecessary, especially on low-DEF
    // targets. Try a restricted alternative instead of banning those foods.
    internal static bool Problematic(MagPlanner.Step[] steps) => steps.Count(s=>Basic(s.Food))>=100 || steps.Any(s=>Premium(s.Food)) || steps.Length>=1500;

    // Preserve all completed steps before a checkpoint. Only accept replayed
    // suffixes with exactly the original integer stats, form and ordered PBs.
    internal static MagPlanner.Result Improve(MagPlanner.Result route, MagPlanner.Character owner,
        JsonElement catalog, JsonElement tables, int[]? allowed, int mode, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!route.Found || route.Steps.Length < 2 || !Problematic(route.Steps)) return route;
        var final=route.Steps[^1].State;
        int rareIndex=Array.FindIndex(route.Steps,s=>MagRouteAnalysis.IsPermanentRare(s.State.Form));
        int examined=0;
        const int budget=90000;
        var best=route.Steps;
        var goal=final.Stats.Select(v=>v/StatScale).ToArray();
        var lookup=new Dictionary<int,(JsonElement Table,int PB)>();
        (JsonElement Table,int PB) Info(int form)
        {
            if(!lookup.TryGetValue(form,out var item))
            {
                var p=catalog.GetProperty($"02{form:X2}").GetProperty("parameters");
                item=(tables[p.GetProperty("FeedTable").GetInt32()],p.GetProperty("PhotonBlast").GetInt32());
                lookup[form]=item;
            }
            return item;
        }
        var foods=Enumerable.Range(0,FoodIds.Length).Where(f=>allowed==null||allowed.Contains(f))
            .OrderBy(f=>Premium(f)).ThenBy(f=>Basic(f)).ThenBy(f=>MagPlanner.Prices[f]).ToArray();
        bool Exact(MagSimulator state) => state.Form==final.Form && state.Level==final.Level && state.Stats.Select(v=>v/StatScale).SequenceEqual(goal) && state.PB.SequenceEqual(final.PB);
        bool Viable(MagSimulator state) => state.Level<=final.Level && !state.Stats.Where((v,i)=>v/StatScale>goal[i]).Any() && state.PB.SequenceEqual(final.PB.Take(state.PB.Length));
        var checkpoints=new List<int>();
        if(rareIndex>=0) checkpoints.Add(rareIndex);
        else
        {
            // Try late checkpoints first; no ownership changes allowed inside the replacement.
            foreach(int level in new[]{100,50,35,10})
            {
                int index=Array.FindIndex(route.Steps,s=>s.State.Level>=level);
                if(index>=0 && index<route.Steps.Length-1 && !checkpoints.Contains(index)) checkpoints.Add(index);
            }
        }
        foreach(int index in checkpoints)
        {
            token.ThrowIfCancellationRequested();
            if(index>=route.Steps.Length-1 || examined>=budget) break;
            var initial=route.Steps[index].State;
            var original=route.Steps.Skip(index+1).ToArray();
            if(!Problematic(original)) continue;
            var feeder=original[0].Feeder??owner;
            if(original.Any(s=>(s.Feeder??owner)!=feeder)) continue;
            // Only replace suffixes; do not modify transfers or the rare evolution.
            void Try(int[] order)
            {
                var state=initial.Copy(); var steps=new List<MagPlanner.Step>();
                foreach(int food in order)
                {
                    while(state.Level<final.Level && steps.Count<2500 && examined<budget)
                    {
                        token.ThrowIfCancellationRequested();
                        var next=state.Copy();
                        next.Feed(Info(state.Form).Table[food],feeder.ClassIndex/4,feeder.Section,feeder.ClassIndex%2==1,f=>Info(f).PB);
                        examined++;
                        if(!Viable(next) || next.Stats.SequenceEqual(state.Stats)) break;
                        if(!next.Stats.Where((v,i)=>state.Stats[i]/StatScale<goal[i] && v>state.Stats[i]).Any()) break;
                        state=next; steps.Add(new(food,state,feeder));
                        if(Exact(state))
                        {
                            var candidate=route.Steps.Take(index+1).Concat(steps).ToArray();
                            if(Score(candidate,mode)<Score(best,mode)) best=candidate;
                            return;
                        }
                    }
                }
            }
            foreach(int food in foods) Try(new[]{food});
            foreach(int first in foods)
            foreach(int second in foods)
            {
                if(examined>=budget) break;
                if(first!=second) Try(new[]{first,second});
            }
        }
        token.ThrowIfCancellationRequested();
        return new MagPlanner.Result(true,best,route.Examined+examined);
    }

    // Free targets from the optimizer have the same route quality pass as manual
    // targets. Try a complete alternative with cheaper foods when needed.
    internal static MagPlanner.Result ImproveFree(MagPlanner.Result route, MagPlanner.Character owner,
        JsonElement catalog, JsonElement tables, int[] goal, int[] wanted, int[]? allowed, int mode, CancellationToken token)
    {
        var best=Improve(route,owner,catalog,tables,allowed,mode,token);
        if(!best.Found || !Problematic(best.Steps)) return best;
        int examined=best.Examined;
        var permitted=Enumerable.Range(0,FoodIds.Length).Where(f=>allowed==null||allowed.Contains(f)).ToArray();
        var reduced=permitted.Where(f=>!Premium(f)).ToArray();
        var common=permitted.Where(f=>!Premium(f)&&!Basic(f)).ToArray();
        foreach(var foods in new[]{reduced,common})
        {
            token.ThrowIfCancellationRequested();
            if(foods.Length==0 || foods.Length==permitted.Length) continue;
            var alt=MagFreePlanner.DiversifiedFeeds(catalog,tables,goal,wanted,owner,foods,token,mode:mode);
            examined+=alt.Examined;
            if(alt.Found && alt.Steps.Length>0 && alt.Steps.All(s=>foods.Contains(s.Food)&&(s.Feeder??owner)==owner) &&
               alt.Steps[^1].State.Stats.Select(x=>x/StatScale).SequenceEqual(goal) && wanted.All(alt.Steps[^1].State.PB.Contains) && Score(alt.Steps,mode)<Score(best.Steps,mode)) best=alt;
        }
        return best with {Examined=examined};
    }

    // If a rare route still uses large quantities of premium supplies, try
    // a restricted alternative including its evolution prefix. The exact
    // target and ownership policy must still hold; keep the verified baseline.
    internal static (MagPlanner.Result, MagPlanner.Character) ImproveRare(MagPlanner.Result route, MagPlanner.Character owner,
        JsonElement catalog, JsonElement tables, int target, int[] wanted, MagPlanner.Character primary,
        bool preferPrimary, bool transfers, int[]? allowed, int mode, CancellationToken token)
    {
        var best=Improve(route,owner,catalog,tables,allowed,mode,token);
        if(!best.Found || !best.Steps.Any(s=>Premium(s.Food))) return (best,owner);
        var reduced=Enumerable.Range(0,FoodIds.Length).Where(f=>!Premium(f)&&(allowed==null||allowed.Contains(f))).ToArray();
        if(reduced.Length==0) return (best,owner);
        var goal=best.Steps[^1].State.Stats.Select(v=>v/StatScale).ToArray();
        var alt=preferPrimary ? MagLateTransfer.Find(catalog,tables,target,goal,wanted,primary,transfers,reduced,mode,token)
            : MagRecipeSelection.FindAdvanced(catalog,tables,target,goal,wanted,transfers,reduced,mode,token);
        int examined=best.Examined+alt.Item1.Examined;
        if(alt.Item1.Found && alt.Item1.Steps.Length>0 && alt.Item1.Steps.All(s=>reduced.Contains(s.Food)) &&
            MagRouteAnalysis.Matches(alt.Item1,alt.Item2,primary,target,false,true,false,goal,wanted) &&
            (transfers || alt.Item1.Steps.All(s=>(s.Feeder??alt.Item2)==alt.Item2)) &&
            (!preferPrimary || !MagLateTransfer.UsesPrimary(best,primary,target) || MagLateTransfer.UsesPrimary(alt.Item1,primary,target)) &&
            MagRouteAnalysis.Summarize(alt.Item1,alt.Item2).Transfers<=MagRouteAnalysis.Summarize(best,owner).Transfers &&
            Score(alt.Item1.Steps,mode)<Score(best.Steps,mode)) return (alt.Item1 with {Examined=examined},alt.Item2);
        return (best with {Examined=examined},owner);
    }

}
