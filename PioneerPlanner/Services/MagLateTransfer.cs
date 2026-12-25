using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using PioneerPlanner.Models;
using static PioneerPlanner.Services.GameConstants;

namespace PioneerPlanner.Services;

// The secondary feeder is used only for the feed that actually creates the
// requested rare form at level 100. Every operation uses the current form table.
internal static class MagLateTransfer
{
    internal static MagPlanner.Character Feed(MagSimulator state, int food, int target,
        MagPlanner.Character owner, bool allowTransfer, JsonElement catalog, JsonElement tables)
    {
        int Param(int form, string key) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        var table = tables[Param(state.Form, "FeedTable")];
        void Apply(MagSimulator m, MagPlanner.Character ch) => m.Feed(table[food], ch.ClassIndex/4, ch.Section, ch.ClassIndex%2==1, f=>Param(f,"PhotonBlast"));
        if (allowTransfer && state.Level >= RareEvolutionLevel-4 && state.Level < RareEvolutionLevel && !MagRouteAnalysis.IsPermanentRare(state.Form))
        {
            var probe = state.Copy(); Apply(probe, owner);
            if (probe.Level == RareEvolutionLevel && probe.Form != target)
            {
                var integerStats = probe.Stats.Select(v=>v/StatScale).ToArray();
                // Prefer a change of Section ID alone if possible, then same ID.
                var helper = MagPlanner.Candidates(target)
                    .Where(ch=>MagEvolutionRules.Balance(ch.Section,integerStats)==0)
                    .OrderBy(ch=>ch.ClassIndex!=owner.ClassIndex).ThenBy(ch=>ch.Section!=owner.Section)
                    .FirstOrDefault();
                if (helper != null)
                {
                    var verified = state.Copy(); Apply(verified,helper);
                    if (verified.Form == target && verified.Level == RareEvolutionLevel)
                    { Apply(state,helper); return helper; }
                }
            }
        }
        Apply(state,owner); return owner;
    }

    internal static MagPlanner.Result Replay(MagRecipe recipe, JsonElement catalog, JsonElement tables,
        MagPlanner.Character owner, bool transfers, int[] wanted, CancellationToken token)
    {
        var state = new MagSimulator { Stats=InitialMagStats(), Synchro=InitialMagSynchro };
        var steps = new List<MagPlanner.Step>();
        foreach (var run in recipe.Steps)
        for (int i=0;i<run.Quantity;i++)
        {
            token.ThrowIfCancellationRequested();
            if (steps.Count>=10000) return new(false,Array.Empty<MagPlanner.Step>(),steps.Count);
            var feeder=Feed(state,run.Food,recipe.TargetForm,owner,transfers,catalog,tables);
            if (state.Stats.Where((v,k)=>v/StatScale>recipe.FinalStats[k]).Any() ||
                (MagRouteAnalysis.IsPermanentRare(state.Form) && state.Form!=recipe.TargetForm) ||
                (state.Level>=RareEvolutionLevel && state.Form!=recipe.TargetForm))
                return new(false,Array.Empty<MagPlanner.Step>(),steps.Count+1);
            steps.Add(new(run.Food,state.Copy(),feeder));
        }
        bool ok=steps.Count>0 && state.Form==recipe.TargetForm && state.Stats.Select(v=>v/StatScale).SequenceEqual(recipe.FinalStats) && wanted.All(state.PB.Contains);
        return new(ok,ok?steps.ToArray():Array.Empty<MagPlanner.Step>(),steps.Count);
    }

    internal static bool UsesPrimary(MagPlanner.Result result, MagPlanner.Character owner, int target)
    {
        if (!result.Found || result.Steps.Length==0) return false;
        int before=InitialMagLevel;
        bool rare=false;
        foreach(var step in result.Steps)
        {
            if ((step.Feeder??owner)!=owner && (rare || before>=RareEvolutionLevel || step.State.Level!=RareEvolutionLevel || step.State.Form!=target)) return false;
            if (!rare && step.State.Level>=RareEvolutionLevel && step.State.Form!=target) return false;
            rare |= step.State.Form==target;
            before=step.State.Level;
        }
        return rare;
    }

    internal static (MagPlanner.Result, MagPlanner.Character) Find(JsonElement catalog, JsonElement tables,
        int target, int[] goal, int[] wanted, MagPlanner.Character owner, bool transfers,
        int[]? allowed, int mode, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int examined=0;
        var recipes=MagRecipeService.Load().Recipes.Where(r=>r.TargetForm==target && r.FinalStats.SequenceEqual(goal) && r.Steps.Length>0 && (allowed==null || r.Steps.All(s=>allowed.Contains(s.Food))))
            .OrderBy(r=>r.Steps.Sum(s=>s.Quantity)).ToArray();
        MagPlanner.Result? best=null;
        // Metadata PB belongs to the original owner. Always inspect the replayed PBs.
        foreach(var recipe in recipes)
        {
            var result=Replay(recipe,catalog,tables,owner,transfers,wanted,token);
            examined+=result.Examined;
            if (!UsesPrimary(result,owner,target)) continue;
            if (best==null || (best.Steps.Any(s=>s.Feeder!=owner) && result.Steps.All(s=>s.Feeder==owner)) ||
                (best.Steps.Any(s=>s.Feeder!=owner)==result.Steps.Any(s=>s.Feeder!=owner) && MagRareTail.Score(result.Steps,mode)<MagRareTail.Score(best.Steps,mode))) best=result;
        }
        if(best!=null) return (best with {Examined=examined},owner);
        // Try a small number of known balanced level-100 prefixes. This is bounded
        // and does not change the stored recipes or claim exhaustive feasibility.
        var prefixes=new List<int[]>();
        foreach(var recipe in recipes)
        {
            token.ThrowIfCancellationRequested();
            var replay=MagRecipeSelection.ReplayExact(recipe,catalog,tables);
            examined+=replay.Examined;
            var first=replay.Steps.FirstOrDefault(s=>s.State.Form==target && s.State.Level==RareEvolutionLevel);
            if(first==null) continue;
            var stats=first.State.Stats.Select(v=>v/StatScale).ToArray();
            if(!prefixes.Any(p=>p.SequenceEqual(stats))) prefixes.Add(stats);
            if(prefixes.Count>=3) break;
        }
        // The catalogue is a source of examples, not a feasibility test.
        foreach (var prefix in MagPrefixSearch.Balanced(goal, target, owner, transfers))
            if (!prefixes.Any(p => p.SequenceEqual(prefix))) prefixes.Add(prefix);
        foreach(var prefix in prefixes)
        {
            token.ThrowIfCancellationRequested();
            var head=MagFreePlanner.FindRarePrefix(catalog,tables,prefix,wanted,owner,target,transfers,allowed,token);
            examined+=head.Examined;
            if (!UsesPrimary(head,owner,target) && MagEvolutionRules.Rare(owner.ClassIndex/4,owner.Section,owner.ClassIndex%2==1)==target &&
                MagEvolutionRules.Balance(owner.Section,prefix)==0)
            {
                head = MagFreePlanner.DiversifiedFeeds(catalog,tables,prefix,wanted,owner,allowed,token,100000,mode);
                examined += head.Examined;
            }
            if(!UsesPrimary(head,owner,target)) continue;
            var last=head.Steps[^1].State;
            var tail=MagPlanner.Extend(last,goal,owner,catalog,tables,token,allowed,mode,100000);
            examined+=tail.Examined;
            if(!tail.Found) continue;
            var result=new MagPlanner.Result(true,head.Steps.Concat(tail.Steps).ToArray(),examined);
            if(UsesPrimary(result,owner,target) && result.Steps[^1].State.Form==target && result.Steps[^1].State.Stats.Select(v=>v/StatScale).SequenceEqual(goal) && wanted.All(result.Steps[^1].State.PB.Contains)) return (result,owner);
        }
        if(!transfers) return (new(false,Array.Empty<MagPlanner.Step>(),examined),owner);
        // Preserve the verified fallback rather than pretending a different route
        // works. The UI explicitly reports that the preferred schedule failed.
        var fallback=MagRecipeSelection.FindAdvanced(catalog,tables,target,goal,wanted,true,allowed,mode,token);
        return (fallback.Item1 with {Examined=examined+fallback.Item1.Examined},fallback.Item2);
    }
}
