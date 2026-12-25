using System;
using System.Collections.Generic;
using System.Linq;

namespace PioneerPlanner.Services;

// A projection over the existing exact references, not a second drop database.
// Keep item codes (including same-name variants) and source contexts intact.
internal sealed record DropTableRow(DropReference Reference, EncyclopediaItem Item,
    string Zone, string NormalName, string UltimateName)
{
    internal string ItemName(bool french) => Item.Name(french);
    internal bool Matches(string query)
    {
        bool Has(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
        return query.Length == 0 || Has(Item.Id) || Has(Item.EnglishName) || Has(Item.FrenchName)
            || Has(Reference.SourceId) || Has(Reference.EnemyName) || Has(NormalName) || Has(UltimateName);
    }
}

// One source per row, ten cells in the canonical Section ID order.
// A cell can contain several references (especially boxes); no name-based merging.
internal sealed record DropMatrixRow(DropReference Source, bool Rare, IReadOnlyList<IReadOnlyList<DropTableRow>> Cells);

internal sealed class DropTableCatalog
{
    internal const int PageSize = 48;
    private static readonly string[] ZoneOrder = { "Forest", "Caves", "Mines", "Ruins", "Temple", "Spaceship", "CentralControl", "Seabed", "Tower", EnemyCatalog.OtherZone };
    internal IReadOnlyList<DropTableRow> Rows { get; }
    internal IReadOnlyList<DropTableRow> UniqueItems { get; }
    private readonly ILookup<string,DropTableRow> _byId;
    internal IEnumerable<DropTableRow> ForItem(string id) => _byId[id];
    private readonly EnemyCatalog _enemies;
    private readonly HashSet<string> _homonymsFr, _homonymsEn;
    private static HashSet<string> Homonyms(EncyclopediaCatalog catalog, bool french) => catalog.All
        .Where(i => !i.Placeholder).GroupBy(i => i.Name(french).Trim(), StringComparer.OrdinalIgnoreCase)
        .Where(g => g.Select(i => i.Id).Distinct(StringComparer.Ordinal).Skip(1).Any())
        .SelectMany(g => g.Select(i => i.Id)).ToHashSet(StringComparer.Ordinal);
    internal string DisplayItemName(DropTableRow row, bool french) =>
        (french ? _homonymsFr : _homonymsEn).Contains(row.Item.Id)
            ? row.ItemName(french) + " · " + row.Item.Id : row.ItemName(french);

    internal DropTableCatalog(EncyclopediaCatalog items, EnemyCatalog enemies)
    {
        _enemies = enemies;
        _homonymsFr = Homonyms(items, true); _homonymsEn = Homonyms(items, false);
        var definitions = enemies.Definitions.ToDictionary(e => e.Id, StringComparer.Ordinal);
        var rows = items.All.SelectMany(item => items.Drops.ForItem(item.Id).Select(reference =>
        {
            definitions.TryGetValue(reference.SourceId, out var enemy);
            string zone = reference.IsEnemySource
                ? enemy == null ? EnemyCatalog.OtherZone : enemies.ZoneFor(enemy, reference.Episode)
                : BoxZone(reference.Episode, reference.SourceId);
            return new DropTableRow(reference, item, zone, enemy?.Name ?? reference.SourceId,
                enemy?.UltimateName ?? reference.SourceId);
        }));
        Rows = Array.AsReadOnly(rows.OrderBy(r => r.Reference.Episode)
            .ThenBy(r => Array.IndexOf(DropPresentation.Difficulties, r.Reference.Difficulty))
            .ThenBy(r => Array.IndexOf(ZoneOrder, r.Zone))
            .ThenBy(r => r.Reference.IsEnemySource ? 0 : 1)
            .ThenBy(r => r.Reference.EnemyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Reference.SourceId, StringComparer.Ordinal)
            .ThenBy(r => DropPresentation.SectionOrder(r.Reference.SectionId))
            .ThenBy(r => r.Item.Id, StringComparer.Ordinal)
            .ThenBy(r => r.Reference.Fraction, StringComparer.Ordinal).ToArray());
        _byId = Rows.ToLookup(r => r.Item.Id, StringComparer.Ordinal);
        UniqueItems = Array.AsReadOnly(_byId.Select(group => group.First()).ToArray());
    }

    internal static string BoxZone(int episode, string id)
    {
        // Explicit mappings of the box area identifiers in the GC corpus.
        return (episode, id) switch
        {
            (1, "Box-Forest1" or "Box-Forest2") => "Forest",
            (1, "Box-Cave1" or "Box-Cave2" or "Box-Cave3") => "Caves",
            (1, "Box-Mine1" or "Box-Mine2") => "Mines",
            (1, "Box-Ruins1" or "Box-Ruins2" or "Box-Ruins3") => "Ruins",
            (2, "Box-VRTempleAlpha" or "Box-VRTempleBeta") => "Temple",
            (2, "Box-VRSpaceshipAlpha" or "Box-VRSpaceshipBeta") => "Spaceship",
            (2, "Box-JungleEast" or "Box-JungleNorth" or "Box-Mountain" or "Box-Seaside") => "CentralControl",
            (2, "Box-SeabedLower" or "Box-SeabedUpper") => "Seabed",
            _ => EnemyCatalog.OtherZone
        };
    }

    internal string[] Zones(int? episode) => ZoneOrder.Where(zone => Rows.Any(r =>
        (!episode.HasValue || r.Reference.Episode == episode.Value) && r.Zone == zone)).ToArray();

    internal DropTableRow[] Filter(int? episode = null, string? difficulty = null, string? zone = null,
        string? section = null, string? query = null)
    {
        string text = query?.Trim() ?? "";
        return Rows.Where(r => (!episode.HasValue || r.Reference.Episode == episode.Value)
            && (string.IsNullOrEmpty(difficulty) || r.Reference.Difficulty == difficulty)
            && (string.IsNullOrEmpty(zone) || r.Zone == zone)
            && (string.IsNullOrEmpty(section) || r.Reference.SectionId == section)
            && r.Matches(text)).ToArray();
    }

    internal DropMatrixRow[] Matrix(int episode, string difficulty, string zone)
    {
        if (episode is not (1 or 2) || !DropPresentation.Difficulties.Contains(difficulty) || !Zones(episode).Contains(zone))
            return Array.Empty<DropMatrixRow>();
        var order = _enemies.Browse(episode, difficulty, null).Select((enemy, index) => (enemy, index))
            .ToDictionary(x => x.enemy.Id, x => x, StringComparer.Ordinal);
        return Filter(episode, difficulty, zone).GroupBy(r => r.Reference.SourceId, StringComparer.Ordinal)
            .OrderBy(g => g.First().Reference.IsEnemySource ? 0 : 1)
            .ThenBy(g => order.TryGetValue(g.Key, out var entry) ? entry.index : int.MaxValue)
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new DropMatrixRow(g.First().Reference,
                order.TryGetValue(g.Key, out var entry) && entry.enemy.Rare,
                Array.AsReadOnly(GameConstants.Sections.Select(section => (IReadOnlyList<DropTableRow>)
                    Array.AsReadOnly(g.Where(r => r.Reference.SectionId == section).ToArray())).ToArray())))
            .ToArray();
    }

    internal static int PageCount(int count) => Math.Max(1, (count + PageSize - 1) / PageSize);
    internal static DropTableRow[] Page(IReadOnlyList<DropTableRow> rows, int page) =>
        rows.Skip(Math.Clamp(page, 0, PageCount(rows.Count) - 1) * PageSize).Take(PageSize).ToArray();
}
