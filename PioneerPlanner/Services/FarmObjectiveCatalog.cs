using System;
using System.Linq;
using System.Collections.Generic;

namespace PioneerPlanner.Services;

// A global, read-only projection of the same references used by the matrix.
// Never mix conditional rare-table fractions with per-enemy calculated rates.
internal static class FarmObjectiveCatalog
{
    internal static DropTableRow[] Items(DropTableCatalog catalog, bool french) => catalog.UniqueItems
        .OrderBy(r => r.ItemName(french), StringComparer.CurrentCultureIgnoreCase)
        .ThenBy(r => r.Item.Id, StringComparer.Ordinal).ToArray();

    internal static DropTableRow[] Objectives(DropTableCatalog catalog, FarmCollection collection, bool french, bool includeOwned) =>
        catalog.UniqueItems.Where(r => collection.IsPriority(r.Item.Id) && (includeOwned || !collection.IsOwned(r.Item.Id)))
            .OrderBy(r => r.ItemName(french), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Item.Id, StringComparer.Ordinal).ToArray();

    internal static int RateGroup(DropReference reference) => reference.IsAcquisitionUnconfirmed ? 2 : reference.CalculatedProbability.HasValue ? 0 : 1;

    // Keep game area names in English; the technical fallback is a localized UI label.
    internal static string ZoneName(string zone) => ZoneName(zone, PioneerPlanner.Localization.Loc.Language == "fr");

    internal static string ZoneName(string zone, bool french) => zone switch
    {
        "Temple" => "Temple VR",
        "Spaceship" => "Spaceship VR",
        "Other" => PioneerPlanner.Localization.Loc.T("Enemies.Zone.Other", french),
        _ => PioneerPlanner.Localization.Loc.T("Enemies.Zone." + zone, false)
    };

    private static int ZoneIndex(string[] zones, string zone)
    {
        int index = Array.IndexOf(zones, zone);
        return index >= 0 ? index : int.MaxValue;
    }

    private static decimal Probability(DropTableRow row) =>
        row.Reference.CalculatedProbability is { } p && p.Denominator > 0 ? p.Numerator / p.Denominator : 0m;

    internal static DropTableRow[] Sources(DropTableCatalog catalog, string id, string? section = null, bool bestRateFirst = false)
    {
        if (!EncyclopediaItemId.TryNormalize(id, out var key)) return Array.Empty<DropTableRow>();
        var grouped = catalog.ForItem(key).Where(r => string.IsNullOrEmpty(section) || r.Reference.SectionId == section)
            .OrderBy(r => RateGroup(r.Reference));
        if (bestRateFirst) return grouped.ThenByDescending(Probability).ToArray();
        // Reuse the canonical zone order shared by the matrix, including Tower and Other.
        var zones = catalog.Zones(null);
        return grouped.ThenBy(r => r.Reference.Episode)
            .ThenBy(r => ZoneIndex(zones, r.Zone))
            .ThenBy(r => Array.IndexOf(DropPresentation.Difficulties, r.Reference.Difficulty))
            .ThenByDescending(Probability).ToArray();
    }
}
