using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

internal sealed record ComparedBuild(OptimizerConstraints Constraints, OptimizerBuild Build,
    IReadOnlyList<string> Priorities, MaterialBudget Budget, IReadOnlyList<OptimizerProgression.Milestone> Milestones);

internal enum ComparisonAdd { Added, DifferentProfile, Full, Duplicate }

// A session-only collection. Every entry owns a snapshot, independent of subsequent UI edits.
internal sealed class OptimizerComparison
{
    internal const int Limit = 4;
    private readonly List<ComparedBuild> _entries = new();
    internal IReadOnlyList<ComparedBuild> Entries => _entries.AsReadOnly();

    internal static bool SameRequest(OptimizerRequest a, OptimizerRequest b) =>
        a.TargetLevel == b.TargetLevel && SameProfile(a.Profile, b.Profile);

    internal static bool SameProfile(OptimizerProfile a, OptimizerProfile b) =>
        (a with { UnitIds = b.UnitIds }) == b && a.UnitIds.SequenceEqual(b.UnitIds);

    internal static ComparedBuild Capture(OptimizerConstraints c, OptimizerBuild build,
        IEnumerable<string> priorities, JsonElement classes)
    {
        var profile = c.Request.Profile with { UnitIds = Array.AsReadOnly(c.Request.Profile.UnitIds.ToArray()) };
        c = c with { Request = c.Request with { Profile = profile }, UnitSlots = Array.AsReadOnly(c.UnitSlots.ToArray()) };
        build = build with { UnitSlots = Array.AsReadOnly(build.UnitSlots.ToArray()), Rows = Array.AsReadOnly(build.Rows.ToArray()) };
        if (!OptimizerMaterials.TryBudget(profile, build.Additional, out var budget) || budget == null)
            throw new ArgumentException("Invalid build budget.");
        return new(c, build, Array.AsReadOnly(priorities.ToArray()), budget,
            OptimizerProgression.Calculate(c.Request, build, classes));
    }

    internal ComparisonAdd Add(ComparedBuild entry)
    {
        if (_entries.Count != 0 && !SameRequest(_entries[0].Constraints.Request, entry.Constraints.Request))
            return ComparisonAdd.DifferentProfile;
        if (_entries.Any(e => e.Constraints.Mode == entry.Constraints.Mode &&
            e.Constraints.KeepMag == entry.Constraints.KeepMag &&
            e.Constraints.UnitSlots.SequenceEqual(entry.Constraints.UnitSlots) &&
            e.Priorities.SequenceEqual(entry.Priorities) &&
            e.Build.Additional == entry.Build.Additional && e.Build.Mag == entry.Build.Mag &&
            e.Build.RequiredMagForm == entry.Build.RequiredMagForm && e.Build.UnitSlots.SequenceEqual(entry.Build.UnitSlots)))
            return ComparisonAdd.Duplicate;
        if (_entries.Count >= Limit) return ComparisonAdd.Full;
        _entries.Add(entry);
        return ComparisonAdd.Added;
    }

    internal void RemoveAt(int index) => _entries.RemoveAt(index);
    internal void Clear() => _entries.Clear();
}
