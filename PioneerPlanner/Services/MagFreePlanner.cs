using static PioneerPlanner.Services.GameConstants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace PioneerPlanner.Services;

// Free evolution: every feeding operation uses the current form's table.
// Fixed-owner runs are tried first to favor easy-to-follow routes; the existing
// bounded search is a fallback using the same owner without transfers.
public static class MagFreePlanner
{
    private sealed record RunNode(MagSimulator State, RunNode? Previous, int Food, int Quantity, int Total, int Penalty);
    private static int SupplyPenalty(int food) => food is 0 or 3 ? 8 : food == 10 ? 12 : food is 2 or 5 or 8 ? 2 : 0;
    // No transfers in free mode: the selected character is the owner of every feed.
    public static (MagPlanner.Result, MagPlanner.Character) Find(JsonElement catalog, JsonElement tables,
    int[] goal, int[] wanted, MagPlanner.Character owner, int[]? allowed, int mode, CancellationToken token)
    {
        if (goal.Length != 4 || goal.Any(x => x<0 || x>MaxMagLevel) || goal[0]<InitialMagLevel || goal.Sum()<InitialMagLevel+1 || goal.Sum()>MaxMagLevel)
        throw new ArgumentException("Invalid free target stats");
        if (owner.ClassIndex<0 || owner.ClassIndex >= GameConstants.Classes.Length || owner.Section<0 || owner.Section >= GameConstants.Sections.Length)
        throw new ArgumentException("Invalid character");
        var result = Runs(catalog, tables, goal, wanted, owner, allowed, token, 80000);
        if (mode == 2)
        {
            var fast = Runs(catalog, tables, goal, wanted, owner, allowed, token, 80000, true);
            int work = result.Examined + fast.Examined;
            if (fast.Found && (!result.Found || fast.Steps.Length < result.Steps.Length)) result = fast;
            result = result with { Examined = work };
        }
        if (result.Found)
        {
            // Long runs of basic recovery items are valid but tedious to buy/feed.
            // Try a bounded alternative using only the permitted supplies minus
            // Monomate/Monofluid. Keep the original unless the alternate is exact
            // and requires fewer feeds. No change to the simulator or catalog.
            int basic = result.Steps.Count(s => s.Food is 0 or 3);
            if (basic >= 200 || result.Steps.Length >= 1500)
            {
                var alternatives = Enumerable.Range(0, FoodIds.Length)
                    .Where(f => f != 0 && f != 3 && (allowed == null || allowed.Contains(f))).ToArray();
                if (alternatives.Length > 0 && basic > 0)
                {
                    var faster = Runs(catalog, tables, goal, wanted, owner, alternatives, token, 160000, true);
                    int examined = result.Examined + faster.Examined;
                    if (faster.Found && faster.Steps.Length < result.Steps.Length)
                    {
                        result = faster;
                        basic = 0;
                    }
                    result = result with { Examined = examined };
                }
                // Also try a speed-oriented beam with the original allowed foods.
                // This covers targets where removing basic fluids entirely is too restrictive.
                var speedy = Runs(catalog, tables, goal, wanted, owner, allowed, token, 160000, true);
                int totalExamined = result.Examined + speedy.Examined;
                if (speedy.Found && speedy.Steps.Length < result.Steps.Length &&
                    speedy.Steps.Count(s => s.Food is 0 or 3) <= basic)
                    result = speedy;
                result = result with { Examined = totalExamined };
            }
            return (result, owner);
        }
        var fallback = MagPlanner.Search(catalog, tables, -1, goal, owner.ClassIndex/4, owner.Section, owner.ClassIndex%2 == 1,
        token, width:100, limit:2500, wanted:wanted, allowed:allowed, mode:mode, transfers:false, budget:150000);
        // Search uses representative class indices; map them back to the exact selected
        // class (same category and sex in the current evolution engine).
        if (fallback.Found && fallback.Steps.Length>0 &&
        fallback.Steps[^1].State.Stats.Select(v => v / StatScale).SequenceEqual(goal) &&
        wanted.All(fallback.Steps[^1].State.PB.Contains))
        return (new MagPlanner.Result(true, fallback.Steps.Select(s => s with { Feeder = owner }).ToArray(),
        result.Examined+fallback.Examined), owner);
        // The run beam can discard paths that require alternating foods to keep
        // DEF below its next integer level. Try a bounded, deterministic search
        // that deliberately varies the initial evolution and feeding priorities.
        var diversified = DiversifiedFeeds(catalog, tables, goal, wanted, owner, allowed, token, mode:mode);
        return (diversified with { Examined = result.Examined + fallback.Examined + diversified.Examined }, owner);
    }

    internal static MagPlanner.Result DiversifiedFeeds(JsonElement catalog, JsonElement tables,
        int[] goal, int[] wanted, MagPlanner.Character owner, int[]? allowed, CancellationToken token,
        int budget = 300000, int mode = 0)
    {
        int examined = 0;
        var foods = Enumerable.Range(0, FoodIds.Length).Where(f => allowed == null || allowed.Contains(f)).ToArray();
        var lookup = new Dictionary<int, (JsonElement Table, int PB)>();
        (JsonElement Table, int PB) Info(int form)
        {
            if (!lookup.TryGetValue(form, out var value))
            {
                var parameters = catalog.GetProperty($"02{form:X2}").GetProperty("parameters");
                value = (tables[parameters.GetProperty("FeedTable").GetInt32()], parameters.GetProperty("PhotonBlast").GetInt32());
                lookup[form] = value;
            }
            return value;
        }
        MagSimulator Feed(MagSimulator state, int food)
        {
            var next = state.Copy();
            next.Feed(Info(state.Form).Table[food], owner.ClassIndex / 4, owner.Section, owner.ClassIndex % 2 == 1, f => Info(f).PB);
            examined++;
            return next;
        }
        bool Viable(MagSimulator state) => !state.Stats.Where((x, i) => x / StatScale > goal[i]).Any() &&
            wanted.Count(pb => !state.PB.Contains(pb)) <= MaxPhotonBlasts - state.PB.Length;
        bool Match(MagSimulator state) => state.Stats.Select(x => x / StatScale).SequenceEqual(goal) && wanted.All(state.PB.Contains);
        MagPlanner.Step[]? best = null;
        long bestScore = long.MaxValue;
        int targetLevel = goal.Sum();
        // Stable ordering, no random seeds. Start with high-MIND and low-DEF
        // alternatives; still respect the caller's permitted foods and owner.
        foreach (int starter in new[] { 0, 3, 6, 7, 1, 4, 2, 5, 8, 9, 10 }.Where(foods.Contains))
        foreach (int order in new[] { 4, 2, 0, 1, 3, 5 })
        foreach (int stick in new[] { 40, 20, 10, 0 })
        foreach (int basicPenalty in new[] { 40, 10, 0 })
        {
            token.ThrowIfCancellationRequested();
            if (examined >= budget) return new(best != null, best ?? Array.Empty<MagPlanner.Step>(), examined);
            var state = new MagSimulator { Stats = InitialMagStats(), Synchro = InitialMagSynchro };
            var path = new List<MagPlanner.Step>();
            int[] weight = { goal[0] > InitialMagLevel ? 1 : 0, 1, 1, 1 };
            weight[1 + order / 2] = 3;
            weight[1 + (order / 2 + 1 + order % 2) % 3] = 2;
            int last = -1;
            void Append(int food, MagSimulator next)
            {
                path.Add(new(food, next, owner)); state = next; last = food;
            }
            // Commit to a viable initial food until level 10 rather than greedily
            // consuming the DEF allowance before the first evolution.
            while (state.Level < Math.Min(FirstEvolutionLevel, targetLevel) && examined < budget && path.Count < 2500)
            {
                token.ThrowIfCancellationRequested();
                var next = Feed(state, starter);
                if (!Viable(next) || next.Stats.SequenceEqual(state.Stats)) break;
                Append(starter, next);
            }
            if (state.Level < Math.Min(FirstEvolutionLevel, targetLevel)) continue;
            while (state.Level < targetLevel && path.Count < 2500 && examined < budget)
            {
                token.ThrowIfCancellationRequested();
                MagSimulator? chosen = null;
                int chosenFood = -1, score = int.MinValue;
                foreach (int food in foods)
                {
                    if (examined >= budget) break;
                    var next = Feed(state, food);
                    if (!Viable(next) || (next.Form == state.Form && next.Stats.SequenceEqual(state.Stats) && next.PB.SequenceEqual(state.PB))) continue;
                    // Integer scoring (scaled by 5) keeps tie breaking reproducible.
                    int rank = 0;
                    for (int k = 0; k < 4; k++)
                        rank += 5 * weight[k] * (Math.Min(goal[k] * StatScale, next.Stats[k]) - Math.Min(goal[k] * StatScale, state.Stats[k]));
                    if (goal[0] == InitialMagLevel || state.Stats[0] / StatScale >= goal[0])
                        rank -= (state.Stats[0] % StatScale > 65 ? 15 : 3) * (next.Stats[0] - state.Stats[0]);
                    rank += food == last ? 5 * stick : 0;
                    if (food == 10) rank -= 60;
                    if (food is 0 or 3) rank -= 5 * basicPenalty;
                    rank += 500 * (wanted.Count(pb => next.PB.Contains(pb)) - wanted.Count(pb => state.PB.Contains(pb)));
                    if (rank > score) { score = rank; chosen = next; chosenFood = food; }
                }
                if (chosen == null) break;
                Append(chosenFood, chosen);
            }
            if (!Match(state) || path.Count == 0) continue;
            // Rank complete, exact candidates using the same practical score as
            // the rest of the planner, not just number of feeds or changes.
            long routeScore = MagRareTail.Score(path,mode);
            if (routeScore < bestScore) { bestScore = routeScore; best = path.ToArray(); }
        }
        return new(best != null, best ?? Array.Empty<MagPlanner.Step>(), examined);
    }

    internal static MagPlanner.Result FindRarePrefix(JsonElement catalog, JsonElement tables,
        int[] goal, int[] wanted, MagPlanner.Character owner, int target, bool transfers, int[]? allowed, CancellationToken token)
    {
        var runs = Runs(catalog,tables,goal,wanted,owner,allowed,token,100000,true,target,transfers);
        if (runs.Found && runs.Steps.Length < 2) return runs;
        if (runs.Found && runs.Steps.Zip(runs.Steps.Skip(1),(a,b)=>a.Food!=b.Food).Count(x=>x) <= 1) return runs;
        var pair = MagPrefixSearch.TwoRuns(catalog,tables,goal,wanted,owner,target,transfers,allowed,token);
        var best = pair.Found && (!runs.Found || pair.Steps.Length < runs.Steps.Length) ? pair : runs;
        return best with { Examined = runs.Examined + pair.Examined };
    }

    private static MagPlanner.Result Runs(JsonElement catalog, JsonElement tables, int[] goal, int[] wanted,
    MagPlanner.Character owner, int[]? allowed, CancellationToken token, int budget, bool faster = false, int rareTarget = -1, bool lateTransfer = false)
    {
        int Param(int form, string key) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        // Materialize table/Photon Blast lookups once for this search.
        var lookup = new Dictionary<int, (JsonElement Table, int PB)>();
        (JsonElement Table, int PB) Info(int form)
        {
            if (!lookup.TryGetValue(form, out var value))
            {
                value = (tables[Param(form, "FeedTable")], Param(form, "PhotonBlast"));
                lookup[form] = value;
            }
            return value;
        }
        MagPlanner.Character Feed(MagSimulator s, int food)
        {
            if(rareTarget>=0) return MagLateTransfer.Feed(s,food,rareTarget,owner,lateTransfer,catalog,tables);
            s.Feed(Info(s.Form).Table[food], owner.ClassIndex/4, owner.Section, owner.ClassIndex%2 == 1, f => Info(f).PB);
            return owner;
        }
        bool Match(MagSimulator s) => (rareTarget<0 || s.Form==rareTarget) && s.Stats.Select(v => v / StatScale).SequenceEqual(goal) && wanted.All(s.PB.Contains);
        int Missing(MagSimulator s) => wanted.Count(pb => !s.PB.Contains(pb));
        bool Viable(MagSimulator s) => (rareTarget<0 || s.Level<RareEvolutionLevel || s.Form==rareTarget) && !s.Stats.Where((v, i) => v / StatScale>goal[i]).Any() && Missing(s) <= MaxPhotonBlasts-s.PB.Length && (s.Form<39 || Missing(s) == 0);
        double Distance(RunNode n) => n.State.Stats.Select((v, i) => Math.Max(0, goal[i]*StatScale-v)).Sum()+Missing(n.State)*600;
        // In the alternative beam, account for food already consumed instead of
        // only ranking by how close a long run has brought the Mag to the target.
        double Rank(RunNode n) => Distance(n) + (faster ? 6.0*n.Total + 1.0*n.Penalty : 0);
        bool Better(RunNode n, RunNode previous) => faster
            ? n.Total < previous.Total || (n.Total == previous.Total && n.Penalty < previous.Penalty)
            : n.Penalty < previous.Penalty || (n.Penalty == previous.Penalty && n.Total < previous.Total);
        string Key(RunNode n) => n.State.Form+":"+string.Join(",", n.State.Stats)+":"+string.Join(",", n.State.PB.OrderBy(x => x))+":"+n.Food;
        var start = new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
        var frontier = new List<RunNode> { new(start, null, -1, 0, 0, 0) };
        int examined = 0;
        MagPlanner.Result Finish(RunNode n)
        {
            var runs = new Stack<RunNode>();
            for (var x = n; x.Previous != null; x = x.Previous) runs.Push(x);
            var state = start.Copy();
            var steps = new List<MagPlanner.Step>();
            foreach (var run in runs) for (int k = 0; k<run.Quantity; k++)
            {
                token.ThrowIfCancellationRequested();
                var feeder=Feed(state, run.Food);
                steps.Add(new(run.Food, state.Copy(), feeder));
            }
            return Match(state)?new(true, steps.ToArray(), examined):new(false, Array.Empty<MagPlanner.Step>(), examined);
        }
        var foods = Enumerable.Range(0, GameConstants.FoodIds.Length).Where(f => allowed == null || allowed.Contains(f)).OrderBy(f => faster ? (f is 0 or 3 ? 10 : 0) : SupplyPenalty(f)).ToArray();
        for (int depth = 0; depth<(faster ? 14 : 10) && frontier.Count>0 && examined<budget; depth++)
        {
            var next = new Dictionary<string, RunNode>();
            RunNode? winner = null;
            void Keep(RunNode node)
            {
                string key = Key(node);
                if (!next.TryGetValue(key, out var previous) || Better(node, previous)) next[key] = node;
            }
            foreach (var n in frontier)
            {
                if (examined >= budget)
                    break;
                foreach (int food in foods)
                {
                    if (food == n.Food || examined >= budget)
                        continue;
                    var state = n.State.Copy();
                    RunNode? last = null;
                    int lastLevel = state.Level, lastForm = state.Form;
                    for (int q = 1; q <= 2500-n.Total && examined<budget; q++)
                    {
                        token.ThrowIfCancellationRequested();
                        if (state.Level >= goal.Sum())
                            break;
                        var before = state.Copy();
                        Feed(state, food);
                        examined++;
                        if (!Viable(state))
                            break;
                        if (state.Form == before.Form && state.Stats.SequenceEqual(before.Stats) && state.PB.SequenceEqual(before.PB))
                            break;
                        bool match = Match(state);
                        if (q <= 3 || q%10 == 0 || state.Level != lastLevel || state.Form != lastForm || match)
                        {
                            var node = new RunNode(state.Copy(), n, food, q, n.Total+q, n.Penalty+q*SupplyPenalty(food));
                            Keep(node);
                            last = node;
                            if (match)
                            {
                                if (winner == null || Better(node, winner)) winner = node;
                                break;
                            }
                        }
                        else last = new RunNode(state.Copy(), n, food, q, n.Total+q, n.Penalty+q*SupplyPenalty(food));
                        lastLevel = state.Level;
                        lastForm = state.Form;
                    }
                    if (last != null) Keep(last);
                }
            }
            if (winner != null)
                return Finish(winner);
            var pool = next.Values.ToArray();
            var selected = new HashSet<RunNode>(ReferenceEqualityComparer.Instance);
            foreach (var n in pool.OrderBy(Rank).ThenBy(n => n.Penalty).Take(8)) selected.Add(n);
            foreach (var g in pool.GroupBy(n => (n.State.Form, string.Join(",", n.State.PB.OrderBy(x => x)))).OrderBy(g => g.Min(Rank)).Take(8)) selected.Add(g.OrderBy(Rank).ThenBy(n => n.Penalty).First());
            for (int i = 0; i<4; i++)
            {
                int k = i;
                if (goal[k]>start.Stats[k] / StatScale) foreach (var n in pool.OrderBy(n => Rank(n)+3*Math.Max(0, goal[k]*StatScale-n.State.Stats[k])).ThenBy(n => n.Penalty).Take(3)) selected.Add(n);
            }
            frontier = selected.OrderBy(Rank).ThenBy(n => n.Penalty).ToList();
        }
        return new(false, Array.Empty<MagPlanner.Step>(), examined);
    }
}
