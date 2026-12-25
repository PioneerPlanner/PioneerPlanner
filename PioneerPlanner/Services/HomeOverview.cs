using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

internal sealed record HomeObjective(string Id, string Name);

// Use the same item identities, language order and eligible drops as the collection.
internal sealed record HomeFarmSummary(CollectionProgress Collection, CollectionProgress Goals,
    IReadOnlyList<HomeObjective> Preview)
{
    internal static HomeFarmSummary? Read(DropTableCatalog catalog, FarmCollection marks, bool french)
    {
        if (marks.LoadError != null || catalog.Rows.Count == 0) return null;
        var goals = CollectionProgress.CountPriorities(catalog.UniqueItems, marks);
        var preview = FarmObjectiveCatalog.Objectives(catalog, marks, french, false)
            .Take(3).Select(row => new HomeObjective(row.Item.Id, catalog.DisplayItemName(row, french))).ToArray();
        return new(CollectionProgress.Count(catalog.UniqueItems, marks), goals, preview);
    }
}

internal sealed record LastSheetPreference(int Version, Guid Id)
{
    internal bool IsValid => Version == 1 && Id != Guid.Empty;

    // Creation date is only a fallback, never presented as a visit.
    internal static Character? Resolve(IReadOnlyList<Character> roster, Guid? id) =>
        roster.FirstOrDefault(c => c.Id == id) ?? roster.MaxBy(c => c.CreatedAt);
}
