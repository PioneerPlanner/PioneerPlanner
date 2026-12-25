using static PioneerPlanner.Services.GameConstants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
namespace PioneerPlanner.Services;

public static class MagPlanner
{
    public sealed record Step(int Food, MagSimulator State, Character? Feeder = null);
    public sealed record Result(bool Found, Step[] Steps, int Examined);
    private sealed record Node(MagSimulator State, Node? Parent, int Food, int Switches = 0, Character? Feeder = null, int Cost = 0);
    public static readonly int[] Prices = GameConstants.FoodPrices;
    static double Preference(Node n, int mode) => mode == 1?n.Cost*0.12:mode == 2?n.Switches*0.01:n.Switches*300+n.Cost*0.005;
    public static Result Search(JsonElement catalog, JsonElement tables, int target, int[] goal, int category, int section, bool female, CancellationToken token, int width = 180, int limit = 2500, int[]? wanted = null, int[]? allowed = null, int mode = 0, bool transfers = false, int budget = 250000)
    {
        if (goal.Length != 4 || goal.Any(x => x<0) || goal[0]<InitialMagLevel || goal.Sum()>MaxMagLevel)
            throw new ArgumentException("Invalid target stats");
        int Param(int form, string key) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        var owner = new Character(category*4+(female?1:0), section);
        token.ThrowIfCancellationRequested();
        // A fixed feeder cannot obtain an Episode II rare at exactly 100
        // without the correct class, sex and the 50/50 Section ID equation.
        if (!transfers && target is >= FirstRareForm and <= LastRareForm && goal.Sum() == RareEvolutionLevel &&
            (MagEvolutionRules.Rare(category,section,female) != target || MagEvolutionRules.Balance(section,goal) != 0))
            return new(false,[],0);
        var requested = (wanted ?? Array.Empty<int>()).Distinct().ToArray();
        var start = new Node(new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro }, null, -1);
        bool Match(Node n) => (target<0 || n.State.Form == target) && n.State.Stats.Select(x => x / StatScale).SequenceEqual(goal) && (wanted == null || wanted.All(n.State.PB.Contains));
        double Score(Node n) => n.State.Stats.Select((x, i) => Math.Max(0, goal[i]*StatScale-x)).Sum()+(target<0 || n.State.Form == target?0:20)+Preference(n, mode)+(wanted?.Count(p => !n.State.PB.Contains(p)) ?? 0)*300;
        string Key(Node n) => requested.Length == 0 ? n.State.Form+":"+string.Join(",", n.State.Stats)+":"+string.Join(",", n.State.PB) : n.State.Form+":"+string.Join(",", n.State.Stats)+":"+string.Join(",", n.State.PB.OrderBy(x => x))+":"+n.Food+":"+n.Feeder;
        int Missing(MagSimulator s) => requested.Count(p => !s.PB.Contains(p));
        bool Viable(MagSimulator s) => Missing(s) <= MaxPhotonBlasts-s.PB.Length && (s.Form<39 || Missing(s) == 0);
        string Group(Node n) => n.State.Form+":"+string.Join(",", n.State.PB.OrderBy(x => x));
        var transferOwners = Enumerable.Range(0, 6).SelectMany(id => new[] { 0, 1, 4, 5, 8, 9 }.Select(c => new Character(c, id))).Append(owner).Distinct().ToArray();
        var localOwners = new[] { owner, new Character(0, section), new Character(4, section),
            new Character(8, section), new Character(1, section), new Character(5, section), new Character(9, section) }.Distinct().ToArray();
        var solo = new[] { owner };
        Result Finish(Node n, bool found, int count)
        {
            var steps = new List<Step>();
            for (var p = n; p.Parent != null; p = p.Parent) steps.Add(new(p.Food, p.State, p.Feeder));
            steps.Reverse();
            return new(found, steps.ToArray(), count);
        }
        var frontier = new List<Node> { start };
        var seen = new HashSet<string> { Key(start) };
        Node best = start;
        int examined = 0;
        // A fixed-owner greedy pass can preserve low DEF when the beam discards
        // alternating foods. Spend at most half the budget, then resume the beam.
        if (target is >= FirstRareForm and <= LastRareForm && goal.Sum() == RareEvolutionLevel &&
            limit >= RareEvolutionLevel && budget >= 10000 &&
            MagEvolutionRules.Rare(category,section,female) == target && MagEvolutionRules.Balance(section,goal) == 0)
        {
            var alt = MagFreePlanner.DiversifiedFeeds(catalog,tables,goal,requested,owner,allowed,token,
                Math.Min(budget / 2,100000),mode);
            examined = alt.Examined;
            if (alt.Found && alt.Steps.Length <= limit && alt.Steps[^1].State.Form == target) return alt;
        }
        for (int depth = 0; depth <= limit && frontier.Count>0; depth++)
        {
            token.ThrowIfCancellationRequested();
            var next = new List<Node>();
            foreach (var n in frontier)
            {
                if (Match(n))
                    return Finish(n, true, examined);
                if (Score(n)<Score(best)) best = n;
                if (depth == limit)
                    continue;
                var table = tables[Param(n.State.Form, "FeedTable")];
                for (int food = 0; food<table.GetArrayLength(); food++)
                {
                    if (allowed != null && !allowed.Contains(food))
                        continue;
                    var probe = n.State.Copy();
                    probe.Feed(table[food], category, section, female, f => Param(f, "PhotonBlast"));
                    int l = probe.Level;
                    bool evolutionWindow = n.State.Form<39 && (n.State.Form == 0 && l >= FirstEvolutionLevel && l<SecondEvolutionLevel || (n.State.Form is 1 or 13 or 25) && l >= SecondEvolutionLevel && l<ThirdEvolutionLevel || l >= ThirdEvolutionLevel && l%EvolutionInterval == 0);
                    // The simulator evaluates evolution after feeding, including feeds
                    // that do not change the integer level. Test representative owners.
                    var feeders = transfers && requested.Length>0 && evolutionWindow ? transferOwners :
                        transfers && evolutionWindow ? localOwners : solo;
                    foreach (var feeder in feeders)
                    {
                        if (examined >= budget) return new(false, Array.Empty<Step>(), examined);
                        var s = feeder == owner?probe:n.State.Copy();
                        if (feeder != owner) s.Feed(table[food], feeder.ClassIndex/4, feeder.Section, feeder.ClassIndex%2 == 1, f => Param(f, "PhotonBlast"));
                        examined++;
                        if (s.Level>goal.Sum() || (target >= 0 && s.Form >= FirstRareForm && s.Form != target) || !Viable(s))
                            continue;
                        if (s.Stats.Where((x, i) => x / StatScale>goal[i]).Any())
                            continue;
                        var child = new Node(s, n, food, n.Switches+(n.Food >= 0 && n.Food != food?1:0), feeder, n.Cost+Prices[food]);
                        if (Match(child))
                            return Finish(child, true, examined);
                        if (seen.Add(Key(child))) next.Add(child);
                    }
                }
            }
            if (requested.Length == 0) frontier = next.OrderBy(Score).Take(width).ToList();
            else
            {
                // Preserve distinct evolution/PB histories instead of letting one
                // statistically attractive branch consume the whole beam.
                var groups = next.GroupBy(Group).Select(g => g.OrderBy(Score).ToArray())
                .OrderBy(g => Missing(g[0].State)).ThenBy(g => Score(g[0])).ToArray();
                frontier = new List<Node>();
                for (int rank = 0; frontier.Count<width; rank++)
                {
                    bool added = false;
                    foreach (var g in groups)
                    {
                        if (rank >= g.Length)
                            continue;
                        frontier.Add(g[rank]);
                        added = true;
                        if (frontier.Count == width)
                            break;
                    }
                    if (!added)
                        break;
                }
            }
        }
        return Finish(best, false, examined);
    }
    // Search by complete runs, not individual food choices. Every edge is replayed
    // through the same simulator as the feeding screen.
    private static Result ExtendRuns(MagSimulator initial, int[] goal, Character ch, JsonElement catalog, JsonElement tables, CancellationToken token, int[]? allowed, int budget)
    {
        int Param(int form, string key) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        var table = tables[Param(initial.Form, "FeedTable")];
        var foods = Enumerable.Range(0, table.GetArrayLength()).Where(f => allowed == null || allowed.Contains(f)).ToArray();
        var root = new Node(initial.Copy(), null, -1);
        var frontier = new List<Node> { root };
        int examined = 0;
        bool Match(Node n) => n.State.Stats.Select(v => v / StatScale).SequenceEqual(goal);
        double Distance(Node n) => n.State.Stats.Select((v, i) => Math.Max(0, goal[i]*StatScale-v)).Sum();
        Result Finish(Node n)
        {
            var steps = new List<Step>();
            for (var p = n; p.Parent != null; p = p.Parent) steps.Add(new(p.Food, p.State, p.Feeder));
            steps.Reverse();
            return new(true, steps.ToArray(), examined);
        }
        if (Match(root))
            return Finish(root);
        for (int runs = 0; runs<8 && frontier.Count>0; runs++)
        {
            var next = new Dictionary<string, Node>();
            Node? winner = null;
            foreach (var n in frontier) foreach (int food in foods)
            {
                if (food == n.Food)
                    continue;
                var current = n;
                int previousLevel = n.State.Level;
                for (int count = 1; count <= 1800 && current.State.Level<goal.Sum(); count++)
                {
                    token.ThrowIfCancellationRequested();
                    if (examined >= budget)
                        return winner != null?Finish(winner):new(false, Array.Empty<Step>(), examined);
                    var state = current.State.Copy();
                    state.Feed(table[food], ch.ClassIndex/4, ch.Section, ch.ClassIndex%2 == 1, f => Param(f, "PhotonBlast"));
                    examined++;
                    if (state.Form != initial.Form || state.Stats.Where((v, i) => v / StatScale>goal[i]).Any())
                        break;
                    if (state.Stats.SequenceEqual(current.State.Stats))
                        break;
                    current = new Node(state, current, food, n.Switches+(n.Food >= 0?1:0), ch, current.Cost+Prices[food]);
                    if (Match(current))
                    {
                        if (winner == null || current.Cost<winner.Cost) winner = current;
                        break;
                    }
                    // Retain boundaries and fractional checkpoints, including short runs.
                    if (count <= 3 || state.Level != previousLevel || count%10 == 0)
                    {
                        string key = string.Join(",", state.Stats)+":"+food;
                        if (!next.TryGetValue(key, out var old) || current.Cost<old.Cost) next[key] = current;
                    }
                    previousLevel = state.Level;
                }
                // Keep the maximal valid run even if it ends between levels.
                if (current != n)
                {
                    string key = string.Join(",", current.State.Stats)+":"+food;
                    if (!next.TryGetValue(key, out var old) || current.Cost<old.Cost) next[key] = current;
                }
            }
            if (winner != null)
                return Finish(winner);
            // Preserve different development orders instead of filling the easiest stats first.
            var pool = next.Values.ToArray();
            var selected = new HashSet<Node>(ReferenceEqualityComparer.Instance);
            foreach (var n in pool.OrderBy(Distance).ThenBy(n => n.Cost).Take(8)) selected.Add(n);
            for (int i = 0; i<4; i++)
            {
                int stat = i;
                if (goal[stat] <= initial.Stats[stat] / StatScale)
                    continue;
                foreach (var n in pool.OrderBy(n => Math.Max(0, goal[stat]*StatScale-n.State.Stats[stat])*4+Distance(n)).ThenBy(n => n.Cost).Take(5)) selected.Add(n);
            }
            frontier = selected.OrderBy(n => n.Switches).ThenBy(Distance).ToList();
        }
        return new(false, Array.Empty<Step>(), examined);
    }

    public static Result Extend(MagSimulator initial, int[] goal, Character ch, JsonElement catalog, JsonElement tables, CancellationToken token, int[]? allowed = null, int mode = 0, int budget = 150000)
    {
        int Param(int form, string key) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        int trials = 0;
        Step[]? bestSteps = null;
        int Changes(Step[] steps) => steps.Zip(steps.Skip(1), (a, b) => a.Food != b.Food?1:0).Sum();
        void Consider(Step[] steps)
        {
            if (bestSteps == null || Changes(steps)<Changes(bestSteps) || (Changes(steps) == Changes(bestSteps) && steps.Length<bestSteps.Length)) bestSteps = steps;
        }
        Result BestOrFailure(int count) => bestSteps != null?new(true, bestSteps, count):new(false, Array.Empty<Step>(), count);
        if (mode == 0 && initial.Form >= FirstRareForm && initial.Form <= LastRareForm && goal.Length == 4 && goal.Sum() <= MaxMagLevel && !initial.Stats.Where((v, i) => v / StatScale>goal[i]).Any())
        {
            var runs = ExtendRuns(initial, goal, ch, catalog, tables, token, allowed, budget/2);
            if (runs.Found)
                return runs;
            trials = runs.Examined;
        }
        // Rare forms retain their feeding table. Try whole feeding runs before beam search.
        if (initial.Form >= FirstRareForm && initial.Form <= LastRareForm && goal.Length == 4 && goal.Sum() <= MaxMagLevel &&
        !initial.Stats.Where((v, i) => v / StatScale>goal[i]).Any())
        {
            var table = tables[Param(initial.Form, "FeedTable")];
            var foods = Enumerable.Range(0, table.GetArrayLength()).Where(f => allowed == null || allowed.Contains(f)).ToArray();
            // Try every priority order; a completed stat may still receive fractional gains.
            var orders = (from a in Enumerable.Range(0, 4) from b in Enumerable.Range(0, 4).Where(i => i != a) from c in Enumerable.Range(0, 4).Where(i => i != a && i != b) select new[] { a, b, c, 6-a-b-c }).ToArray();
            // Round-robin the first stat so difficult stats get an early chance.
            foreach (var order in orders.OrderBy(o => Array.IndexOf(new[] { 0, 3, 2, 1 }, o[0]) + 4*Array.IndexOf(orders.Where(x => x[0] == o[0]).ToArray(), o)))
            {
                var state = initial.Copy();
                var steps = new List<Step>();
                foreach (int stat in order)
                {
                    while (state.Stats[stat] / StatScale<goal[stat] && state.Level<MaxMagLevel && steps.Count<2500)
                    {
                        token.ThrowIfCancellationRequested();
                        int bestFood = -1;
                        MagSimulator? best = null;
                        double bestScore = double.NegativeInfinity;
                        foreach (int food in foods)
                        {
                            if (trials >= budget*4/5)
                                goto BeamFallback;
                            var candidate = state.Copy();
                            candidate.Feed(table[food], ch.ClassIndex/4, ch.Section, ch.ClassIndex%2 == 1, f => Param(f, "PhotonBlast"));
                            trials++;
                            if (candidate.Form != initial.Form || candidate.Stats.Where((v, i) => v / StatScale>goal[i]).Any())
                                continue;
                            int gain = candidate.Stats[stat]-state.Stats[stat];
                            if (gain <= 0)
                                continue;
                            double score = gain*100;
                            for (int i = 0; i<4; i++) if (i != stat) score += Math.Min(goal[i]*StatScale, candidate.Stats[i])-Math.Min(goal[i]*StatScale, state.Stats[i]);
                            if (mode == 1) score -= Prices[food]*0.01;
                            if (mode == 0 && steps.Count>0 && steps[^1].Food == food) score += 250;
                            if (score>bestScore)
                            {
                                bestScore = score;
                                bestFood = food;
                                best = candidate;
                            }
                        }
                        if (best == null)
                            break;
                        state = best;
                        steps.Add(new Step(bestFood, state, ch));
                    }
                }
                if (state.Stats.Select(v => v / StatScale).SequenceEqual(goal))
                {
                    if (mode != 0)
                        return new(true, steps.ToArray(), trials);
                    Consider(steps.ToArray());
                    if (Changes(bestSteps!) <= 2)
                        return BestOrFailure(trials);
                }
            }
        }
        BeamFallback:
        if (bestSteps != null)
            return BestOrFailure(trials);
        var start = new Node(initial.Copy(), null, -1);
        var frontier = new List<Node> { start };
        var seen = new HashSet<string>();
        int examined = trials;
        double Score(Node n) => n.State.Stats.Select((v, i) => Math.Max(0, goal[i]*StatScale-v)+4*Math.Max(0, v-goal[i]*StatScale-99)).Sum()+Preference(n, mode);
        for (int depth = 0; depth<1800 && frontier.Count>0; depth++)
        {
            token.ThrowIfCancellationRequested();
            var next = new List<Node>();
            foreach (var n in frontier)
            {
                if (n.State.Stats.Select(v => v / StatScale).SequenceEqual(goal))
                {
                    var steps = new List<Step>();
                    for (var p = n; p.Parent != null; p = p.Parent) steps.Add(new(p.Food, p.State, p.Feeder));
                    steps.Reverse();
                    return new(true, steps.ToArray(), examined);
                }
                if (n.State.Level >= MaxMagLevel)
                    continue;
                var table = tables[Param(n.State.Form, "FeedTable")];
                for (int food = 0; food<table.GetArrayLength(); food++)
                {
                    if (allowed != null && !allowed.Contains(food))
                        continue;
                    if (examined >= budget) return new(false, Array.Empty<Step>(), examined);
                    var s = n.State.Copy();
                    s.Feed(table[food], ch.ClassIndex/4, ch.Section, ch.ClassIndex%2 == 1, f => Param(f, "PhotonBlast"));
                    examined++;
                    if (s.Form != initial.Form || s.Stats.Where((v, i) => v / StatScale>goal[i]).Any())
                        continue;
                    var key = string.Join(",", s.Stats)+":"+food;
                    if (s.Stats.Select(v => v / StatScale).SequenceEqual(goal))
                    {
                        var steps = new List<Step> { new(food, s, ch) };
                        for (var p = n; p.Parent != null; p = p.Parent) steps.Add(new(p.Food, p.State, p.Feeder));
                        steps.Reverse();
                        return new(true, steps.ToArray(), examined);
                    }
                    if (seen.Add(key)) next.Add(new(s, n, food, n.Switches+(n.Food >= 0 && n.Food != food?1:0), ch, n.Cost+Prices[food]));
                }
            }
            frontier = next.OrderBy(Score).Take(180).ToList();
        }
        return new(false, Array.Empty<Step>(), examined);
    }

    public sealed record Character(int ClassIndex, int Section);
    public static Character[] Candidates(int target)
    {
        return (from c in Enumerable.Range(0, GameConstants.Classes.Length) from id in Enumerable.Range(0, GameConstants.Sections.Length)
        where target<FirstRareForm || MagEvolutionRules.Rare(c/4, id, c%2 == 1) == target
        select new Character(c, id)).ToArray();
    }
}
