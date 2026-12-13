using System;
using System.Collections.Generic;
using System.Linq;

namespace PioneerPlanner.Services;

internal enum CollectionFilter { All, Owned, Missing, Priority }

// Progress counts unique canonical item identities, not acquisition references.
internal readonly record struct CollectionProgress(int Owned, int Total)
{
    internal double Percent => Total == 0 ? 0 : 100.0 * Owned / Total;
    internal static CollectionProgress Count(IEnumerable<DropTableRow> rows, FarmCollection collection)
    {
        var ids = rows.Select(r => r.Item.Id).Distinct(StringComparer.Ordinal).ToArray();
        return new(ids.Count(collection.IsOwned), ids.Length);
    }
    internal static CollectionProgress CountPriorities(IEnumerable<DropTableRow> rows, FarmCollection collection)
    {
        var ids = rows.Select(r => r.Item.Id).Distinct(StringComparer.Ordinal).Where(collection.IsPriority).ToArray();
        return new(ids.Count(collection.IsOwned), ids.Length);
    }
    internal static DropMatrixRow[] Filter(DropMatrixRow[] rows, FarmCollection collection, CollectionFilter status)
    {
        if (status == CollectionFilter.All || collection.LoadError != null) return rows;
        return rows.Select(row => row with
        {
            Cells = Array.AsReadOnly(row.Cells.Select(cell => (IReadOnlyList<DropTableRow>)Array.AsReadOnly(cell
                .Where(r => status == CollectionFilter.Priority
                    ? collection.IsPriority(r.Item.Id) && !collection.IsOwned(r.Item.Id)
                    : collection.IsOwned(r.Item.Id) == (status == CollectionFilter.Owned)).ToArray())).ToArray())
        }).Where(row => row.Cells.Any(cell => cell.Count > 0)).ToArray();
    }
}
