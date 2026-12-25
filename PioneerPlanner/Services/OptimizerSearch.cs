using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Exhaustive automatic Unit combinations for a fixed Mag or verified rare seeds.
// Free Mag search remains bounded. Its winning Mag gets a final exact Unit/material pass.
internal static class OptimizerSearch
{
    internal static readonly string[] Stats = { "ATP", "DFP", "MST", "ATA", "EVP", "LCK" };
    private static readonly int[] MagFactor = { 4, 2, 4, 1, 0, 0 }; // half-point units
    private static readonly int[] UnitMap = { 0, 2, 3, 4, -1, -1, 1, 5 };
    private sealed record Candidate(int[] Mat, int[] Mag, string?[] Slots, Score Score);
    private readonly record struct Score(int PriorityCaps, double PriorityCoverage, int Caps, double Coverage,
        int Excess, int Materials, int AutoUsed) : IComparable<Score>
    {
        public int CompareTo(Score b)
        {
            int c = PriorityCaps.CompareTo(b.PriorityCaps); if (c != 0) return c;
            c = Math.Round(PriorityCoverage, 10).CompareTo(Math.Round(b.PriorityCoverage, 10)); if (c != 0) return c;
            c = Caps.CompareTo(b.Caps); if (c != 0) return c;
            c = Math.Round(Coverage, 10).CompareTo(Math.Round(b.Coverage, 10)); if (c != 0) return c;
            c = b.Excess.CompareTo(Excess); if (c != 0) return c;
            c = b.Materials.CompareTo(Materials); if (c != 0) return c;
            return b.AutoUsed.CompareTo(AutoUsed);
        }
    }

    internal static OptimizerBuild Solve(OptimizerConstraints input, JsonElement classes,
        IReadOnlyDictionary<string, OptimizerUnit> units, IReadOnlyCollection<string>? priorities = null,
        CancellationToken token = default, string? dataPath = null)
    {
        token.ThrowIfCancellationRequested();
        var c = input with { Additional = new() };
        if (!OptimizerMaterials.TryBudget(c.Request.Profile, new(), out var budget) || budget is null)
            throw new ArgumentException("Invalid consumed materials.");
        if (c.UnitSlots.Count != 4) throw new ArgumentException("Four slots required.");
        bool android = MaterialInference.IsAndroid(c.Request.Profile.ClassName);
        var locked = OptimizerMags.Resolve(c);
        if (c.KeepMag && c.RequiredMagForm.HasValue)
            throw new ArgumentException("Cannot impose a new form on a locked Mag.");
        var rare = c.RequiredMagForm.HasValue
            ? OptimizerRareMags.LoadVerified(c.RequiredMagForm.Value, android, token, dataPath) : null;
        int[] ToSeed(OptimizerMag m) => new[] { m.Pow, m.Def, m.Mind, m.Dex, 0, 0 };
        var baseline = OptimizerMaterials.Project(c, classes);
        var natural = Stats.Select(s => baseline.Single(r => r.Stat == s).Raw * 2).ToArray();
        var cap = Stats.Select(s => baseline.Single(r => r.Stat == s).Cap!.Value * 2).ToArray();
        var active = Enumerable.Range(0, 6).Where(i => cap[i] > 0).ToArray();
        var priority = active.Where(i => priorities?.Contains(Stats[i]) == true).ToArray();
        int[] magStart = locked == null ? new[] { 0, 5, 0, 0, 0, 0 } : new[] { locked.Pow, locked.Def, locked.Mind, locked.Dex, 0, 0 };
        var seeds = rare == null ? new[] { magStart } : rare.Select(ToSeed).ToArray();
        bool fixedMag = locked != null || rare != null;
        var auto = Enumerable.Range(0, 4).Where(i => c.UnitSlots[i] is null).ToArray();
        // The broad search starts with the strongest direct units and Ability;
        // fixed slots can still use every item in the catalog, including support units.
        var eligibleUnits = units.Values.Where(u => u.Amount > 0 &&
            (u.Stat == 8 || (u.Stat >= 0 && u.Stat < 8 && UnitMap[u.Stat] >= 0 && (!android || u.Stat != 1)))).ToArray();
        var choices = new[] { "" }.Concat(eligibleUnits.GroupBy(u => u.Stat).Select(g => g.OrderByDescending(u => u.Amount).ThenBy(u => u.Id, StringComparer.Ordinal).First().Id)
            .OrderBy(x => x, StringComparer.Ordinal)).ToArray();
        var allOrders = new List<int[]>();
        void Permute(List<int> prefix, List<int> remaining)
        {
            if (remaining.Count == 0) { allOrders.Add(prefix.ToArray()); return; }
            foreach (int i in remaining) Permute(new List<int>(prefix) { i }, remaining.Where(x => x != i).ToList());
        }
        if (!fixedMag) Permute(new(), active.ToList());
        // Broad pass: one order for each ordered pair of leading stats plus its reverse.
        var priorityFlags = Stats.Select((_, i) => priority.Contains(i)).ToArray();
        var fillOrder = active.Where(i => i != 3).OrderByDescending(i => priorityFlags[i])
            .ThenBy(i => cap[i]).ThenBy(i => i).ToArray();
        var broadOrders = allOrders.GroupBy(o => (o[0], o[1])).SelectMany(g => new[] { g.First(), g.Last() }).ToArray();
        Candidate? best = null;
        var finalists = new List<Candidate>();
        int checkedCount = 0;
        int[] UnitRaw(string?[] slots)
        {
            var raw = (int[])natural.Clone();
            foreach (var id in slots)
            {
                if (string.IsNullOrEmpty(id)) continue;
                if (!units.TryGetValue(id, out var u)) throw new ArgumentException("Unknown unit: " + id);
                if (u.Stat == 8)
                {
                    foreach (int i in active) if (i != 3) raw[i] += 2 * u.Amount;
                    // All catalog Ability amounts are multiples of 5; ATA may be a half point.
                    raw[3] += u.Amount / 5;
                }
                else if (u.Stat >= 0 && u.Stat < 8 && UnitMap[u.Stat] >= 0 && active.Contains(UnitMap[u.Stat]))
                    raw[UnitMap[u.Stat]] += 2 * u.Amount;
            }
            return raw;
        }
        int[] replaceOrder = [0, 2, 1];
        bool[] both = [true, false], floors = [false, true];
        var magIndices = active.Where(i => MagFactor[i] > 0).ToArray();
        Candidate Evaluate(string?[] slots, int[] baseRaw, int[] order, bool magFirst, bool roundDown, int[] seed)
        {
            var raw = (int[])baseRaw.Clone(); var mat = new int[6]; var mag = (int[])seed.Clone();
            for (int i = 0; i < 6; i++) raw[i] += mag[i] * MagFactor[i];
            int mr = budget.CommonRemaining, gr = fixedMag ? 0 : 195;
            void Allocate(int i, bool useMag)
            {
                int rate = useMag ? MagFactor[i] : i == 3 ? 0 : 4;
                if (rate == 0 || cap[i] == 0) return;
                int gap = Math.Max(0, cap[i] - raw[i]);
                int need = (gap + (roundDown ? 0 : rate - 1)) / rate;
                int count = Math.Min(need, useMag ? gr : mr);
                if (useMag) { mag[i] += count; gr -= count; } else { mat[i] += count; mr -= count; }
                raw[i] += count * rate;
            }
            foreach (int i in order) { Allocate(i, magFirst); Allocate(i, !magFirst); }
            // A second pass can close odd deficits or use resources left by the floor pass.
            foreach (int i in order)
            {
                if (raw[i] >= cap[i]) continue;
                int rate = MagFactor[i];
                if (rate > 0 && gr > 0 && cap[i] - raw[i] <= rate) { mag[i]++; gr--; raw[i] += rate; }
                else if (i != 3 && mr > 0 && cap[i] - raw[i] <= 4) { mat[i]++; mr--; raw[i] += 4; }
            }
            // Fill the new MAG to 200. First replace proposed materials without losing stats.
            foreach (int i in replaceOrder)
            {
                if (cap[i] == 0) continue;
                int cost = 4 / MagFactor[i];
                int replace = Math.Min(mat[i], gr / cost);
                mat[i] -= replace; mag[i] += replace * cost; gr -= replace * cost; mr += replace;
            }
            while (gr > 0)
            {
                // Prefer useful points; once no useful MAG gain remains, choose smallest waste.
                int i = -1, waste = int.MaxValue;
                double gain = -1;
                foreach (int j in magIndices)
                {
                    int useful = Math.Min(MagFactor[j], Math.Max(0, cap[j] - raw[j]));
                    double ratio = useful / (double)cap[j];
                    int extra = MagFactor[j] - useful;
                    if (ratio > gain || (ratio == gain && extra < waste))
                    { i = j; gain = ratio; waste = extra; }
                }
                int gap = Math.Max(0, cap[i] - raw[i]);
                int n = gap == 0 ? gr : Math.Min(gr, (gap + MagFactor[i] - 1) / MagFactor[i]);
                mag[i] += n; raw[i] += n * MagFactor[i]; gr -= n;
            }
            // Remove only additional materials whose removal cannot reduce effective stats.
            foreach (int i in active)
            {
                int remove = Math.Min(mat[i], Math.Max(0, raw[i] - cap[i]) / 4);
                mat[i] -= remove; raw[i] -= 4 * remove; mr += remove;
            }
            // Fill any remaining useful material budget, never spending on already capped stats.
            foreach (int i in order)
            {
                if (i == 3) continue;
                int count = Math.Min(mr, (Math.Max(0, cap[i] - raw[i]) + 3) / 4);
                mat[i] += count; raw[i] += 4 * count; mr -= count;
            }
            return Scored(mat, mag, slots, raw);
        }
        Score Measure(ReadOnlySpan<int> raw, int spent, int occupied)
        {
            int capped = 0, priorityCapped = 0, excess = 0;
            double coverage = 0, priorityCoverage = 0;
            foreach (int i in active)
            {
                bool full = raw[i] >= cap[i];
                double ratio = full ? 1 : raw[i] / (double)cap[i];
                if (full) { capped++; excess += raw[i] - cap[i]; }
                coverage += ratio;
                if (priorityFlags[i])
                {
                    if (full) priorityCapped++;
                    priorityCoverage += ratio;
                }
            }
            checkedCount++;
            return new(priorityCapped, priorityCoverage, capped, coverage, excess, spent, occupied);
        }
        int Occupied(string?[] slots)
        {
            int used = 0;
            foreach (int i in auto) if (!string.IsNullOrEmpty(slots[i])) used++;
            return used;
        }
        Candidate Scored(int[] mat, int[] mag, string?[] slots, int[] raw) =>
            new(mat, mag, slots, Measure(raw, mat.Sum(), Occupied(slots)));

        // Choose which stats finish capped. Each remaining non-capping material
        // has constant gain 4/cap. Priorities precede all other stats.
        // Scratch space is local to this call, including concurrent searches.
        Candidate? ExactPass(string?[] slots, int[] baseRaw, int[] mag, Candidate? incumbent)
        {
            token.ThrowIfCancellationRequested();
            Span<int> start = stackalloc int[6];
            Span<int> need = stackalloc int[6];
            Span<int> indices = stackalloc int[5];
            int count = 0, total = 0, occupied = Occupied(slots);
            int budgetLeft = budget.CommonRemaining;
            for (int i = 0; i < 6; i++) start[i] = baseRaw[i] + mag[i] * MagFactor[i];
            if (incumbent != null && incumbent.Score.Caps == active.Length)
            {
                // A full-cap solution can only be beaten by another full-cap
                // solution. Materials cannot raise ATA or undo existing excess.
                if (start[3] < cap[3]) return incumbent;
                int excess = 0;
                foreach (int i in active) excess += Math.Max(0, start[i] - cap[i]);
                if (excess > incumbent.Score.Excess) return incumbent;
            }
            if (budgetLeft == 0)
            {
                var score = Measure(start, 0, occupied);
                if (incumbent == null || score.CompareTo(incumbent.Score) > 0)
                    return new(new int[6], mag, (string?[])slots.Clone(), score);
                return incumbent;
            }
            foreach (int i in fillOrder)
            {
                if (start[i] >= cap[i]) continue;
                indices[count++] = i;
                need[i] = (cap[i] - start[i] + 3) / 4;
                total += need[i];
            }
            if (total > budgetLeft && incumbent != null && incumbent.Score.Caps == active.Length) return incumbent;
            Span<int> mat = stackalloc int[6];
            Span<int> raw = stackalloc int[6];
            int all = (1 << count) - 1;
            // If all deficits are affordable, only the all-caps subset can win.
            int first = total <= budgetLeft ? all : 0;
            for (int mask = first; mask <= all; mask++)
            {
                int remaining = budgetLeft;
                mat.Clear();
                for (int j = 0; j < count; j++)
                {
                    if ((mask & (1 << j)) == 0) continue;
                    int i = indices[j];
                    mat[i] = need[i]; remaining -= need[i];
                }
                if (remaining < 0) continue;
                for (int j = 0; j < count && remaining > 0; j++)
                {
                    int i = indices[j];
                    if (mat[i] != 0) continue;
                    mat[i] = Math.Min(remaining, need[i] - 1);
                    remaining -= mat[i];
                }
                for (int i = 0; i < 6; i++) raw[i] = start[i] + 4 * mat[i];
                var score = Measure(raw, budgetLeft - remaining, occupied);
                if (incumbent == null || score.CompareTo(incumbent.Score) > 0)
                    incumbent = new(mat.ToArray(), mag, (string?[])slots.Clone(), score);
            }
            return incumbent;
        }
        Candidate ExactMaterials(string?[] slots, int[] baseRaw, int[] mag) =>
            ExactPass(slots, baseRaw, mag, null)!;

        // Unit order is immaterial to capped stats. Enumerate multisets with
        // repetition, keeping reserved and fixed slots at their original indices.
        var completeChoices = new[] { "" }.Concat(eligibleUnits.GroupBy(u => (u.Stat, u.Amount))
            .Select(g => g.OrderBy(u => u.Id, StringComparer.Ordinal).First().Id)
            .OrderBy(x => x, StringComparer.Ordinal)).ToArray();
        void SweepUnits(int[][] mags)
        {
            var slots = c.UnitSlots.ToArray();
            var raw = UnitRaw(slots);
            var effects = completeChoices.Select(id =>
            {
                var bonus = UnitRaw([id]);
                for (int i = 0; i < 6; i++) bonus[i] -= natural[i];
                return bonus;
            }).ToArray();
            // A direct bonus to an already capped stat only wastes a slot.
            // Use the smallest contribution across all eligible MAGs as a safe bound.
            int[] minMag = new int[6];
            foreach (int i in magIndices) minMag[i] = mags.Min(m => m[i]) * MagFactor[i];
            int[] directStats = completeChoices.Select(id =>
                id == "" || units[id].Stat == 8 ? -1 : UnitMap[units[id].Stat]).ToArray();
            void Visit(int depth, int first)
            {
                if (depth == auto.Length)
                {
                    foreach (var mag in mags) best = ExactPass(slots, raw, mag, best);
                    return;
                }
                for (int k = first; k < completeChoices.Length; k++)
                {
                    int stat = directStats[k];
                    if (stat >= 0 && raw[stat] + minMag[stat] >= cap[stat]) continue;
                    slots[auto[depth]] = completeChoices[k];
                    for (int i = 0; i < 6; i++) raw[i] += effects[k][i];
                    Visit(depth + 1, k);
                    for (int i = 0; i < 6; i++) raw[i] -= effects[k][i];
                }
            }
            Visit(0, 0);
        }
        Candidate Explore(string?[] slots, IEnumerable<int[]> orders)
        {
            token.ThrowIfCancellationRequested();
            var raw = UnitRaw(slots); Candidate? local = null;
            foreach (var order in orders)
            {
                token.ThrowIfCancellationRequested();
                foreach (var seed in seeds)
                    foreach (bool magFirst in both) foreach (bool floor in floors)
                        {
                            var a = Evaluate(slots, raw, order, magFirst, floor, seed);
                            if (local == null || a.Score.CompareTo(local.Score) > 0) local = a;
                        }
            }
            return local!;
        }
        void EnumerateSlots(int depth, int first, string?[] slots)
        {
            if (depth == auto.Length)
            {
                var local = Explore((string?[])slots.Clone(), auto.Length == 0 ? allOrders : broadOrders);
                if (best == null || local.Score.CompareTo(best.Score) > 0) best = local;
                if (auto.Length > 0 && !fixedMag)
                {
                    finalists.Add(local);
                    finalists.Sort((a, b) => b.Score.CompareTo(a.Score));
                    if (finalists.Count > 12) finalists.RemoveAt(12);
                }
                return;
            }
            for (int i = first; i < choices.Length; i++) { slots[auto[depth]] = choices[i]; EnumerateSlots(depth + 1, i, slots); }
        }
        if (fixedMag) SweepUnits(seeds);
        else
        {
            EnumerateSlots(0, 0, c.UnitSlots.ToArray());
            foreach (var finalist in finalists)
            {
                var improved = Explore(finalist.Slots, allOrders);
                if (improved.Score.CompareTo(best!.Score) > 0) best = improved;
            }
            // Refine the winning candidate without ever accepting a lower score. Recompute the
            // entire material allocation after each change, so Mag/units and materials cooperate.
            // All weaker direct-stat units are eligible in this local pass, but fixed slots never move.
            var initial = best ?? throw new InvalidOperationException("No candidate evaluated.");
            var refined = ExactMaterials(initial.Slots, UnitRaw(initial.Slots), initial.Mag);
            best = refined.Score.CompareTo(initial.Score) > 0 ? refined : initial;
            const int maxRefinementRounds = 8;
            for (int round = 0; round < maxRefinementRounds; round++)
            {
                token.ThrowIfCancellationRequested();
                var current = best!;
                var next = current;
                void Consider(Candidate candidate)
                {
                    if (candidate.Score.CompareTo(next.Score) > 0) next = candidate;
                }
                {
                    var raw = UnitRaw(current.Slots);
                    foreach (int from in magIndices)
                        foreach (int to in magIndices)
                        {
                            if (from == to) continue;
                            foreach (int count in new[] { 1, 2, 4, 8, 16 })
                            {
                                if (current.Mag[from] - count < (from == 1 ? GameConstants.InitialMagLevel : 0)) continue;
                                var changed = (int[])current.Mag.Clone(); changed[from] -= count; changed[to] += count;
                                Consider(ExactMaterials(current.Slots, raw, changed));
                            }
                        }
                }
                foreach (int slot in auto)
                    foreach (var id in completeChoices)
                    {
                        if (id == current.Slots[slot]) continue;
                        var changed = (string?[])current.Slots.Clone(); changed[slot] = id;
                        var raw = UnitRaw(changed);
                        Consider(ExactMaterials(changed, raw, current.Mag));
                    }
                if (next.Score.CompareTo(current.Score) <= 0) break;
                best = next;
            }
            if (auto.Length > 0) SweepUnits([best!.Mag]);
        }
        token.ThrowIfCancellationRequested();
        var winner = best!;
        var allocation = new MaterialAllocation(winner.Mat[0], winner.Mat[1], winner.Mat[2], winner.Mat[4], winner.Mat[5], budget.HpRemaining, budget.TpRemaining);
        var finalMag = new OptimizerMag(winner.Mag[1], winner.Mag[0], winner.Mag[3], winner.Mag[2]);
        var finalSlots = Array.AsReadOnly(winner.Slots);
        var rows = OptimizerUnits.Project(c with { Additional = allocation, UnitSlots = finalSlots }, classes, units, finalMag);
        return new(allocation, finalMag, finalSlots, rows,
            rows.Count(r => r.Cap > 0 && r.Effective >= r.Cap.Value), active.Length, checkedCount, c.RequiredMagForm);
    }
}
