using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;

namespace PioneerPlanner.Services;

// Raw rare-table references, not verified per-kill probabilities. The four mode
// branches in the shipped data are identical; use Normal as the source only.
internal sealed record DropReference(string ItemId, int Episode, string Difficulty, string SectionId,
    string SourceId, string Fraction, string EnemyName, int? LocalDar = null)
{
    public string Context => $"{Loc.T("Drops.Episode")} {Episode} · {Loc.T("Drops.Difficulty." + Difficulty)} · {SectionId}";
    public string Source => SourceId.StartsWith("Box-", StringComparison.Ordinal)
        ? Loc.T("Drops.Box") + " — " + SourceId[4..] : EnemyName;
    internal bool IsTechnical => EnemyCatalog.IsTechnicalSource(Episode, SourceId);
    public bool IsEnemySource => !SourceId.StartsWith("Box-", StringComparison.Ordinal);
    // A reference in the raw table does not establish that the boss actually drops it.
    // Keep this qualification scoped to the audited item/source pairs, not all bosses or items.
    public bool IsAcquisitionUnconfirmed =>
        (Episode == 1 && (SourceId is "DARK_FALZ_2" or "DARK_FALZ_3")
            && (ItemId is "010227" or "010231" or "010232"))
        || (Episode == 2 && SourceId == "OLGA_FLOW_2" && ItemId == "030E01");
    public string AcquisitionWarning => IsAcquisitionUnconfirmed ? Loc.T("Drops.AcquisitionUnconfirmed") : "";
    public string RawRate => Fraction;
    // Only calculate a per-enemy probability when the local DAR is known and
    // the acquisition is not explicitly unconfirmed. Keep the raw table intact.
    internal (decimal Numerator, decimal Denominator)? CalculatedProbability =>
        IsEnemySource && !IsTechnical && !IsAcquisitionUnconfirmed
            ? DropPresentation.CalculateProbability(Fraction, LocalDar) : null;
    internal string FormatDisplayRate(bool french) => CalculatedProbability is { } p
        ? DropPresentation.FormatProbability(p.Numerator, p.Denominator, french)
        : DropPresentation.FormatUnitRate(Fraction, french) + "\n" + Loc.T("Drops.RawMarker", french);
    public string DisplayRate => FormatDisplayRate(Loc.Language == "fr");
    public string DisplayRateNote => Loc.F("Drops.OriginalFraction", Fraction) + "\n" + RateNote
        + (CalculatedProbability is { } p ? "\n" + Loc.F("Drops.CalculatedFraction",
            p.Numerator.ToString(CultureInfo.InvariantCulture) + "/" + p.Denominator.ToString(CultureInfo.InvariantCulture)) : "")
        + (IsAcquisitionUnconfirmed ? "\n" + AcquisitionWarning : "");
    public string RateNote => SourceId.StartsWith("Box-", StringComparison.Ordinal)
        ? Loc.T("Drops.DarBox") : LocalDar is int dar
            ? Loc.F("Drops.DarKnown", dar) : Loc.T("Drops.DarMissing");
    public string SectionColor
    {
        get
        {
            int index = Array.IndexOf(GameConstants.Sections, SectionId);
            return index >= 0 ? GameConstants.SectionColors[index] : "#ACC2D6";
        }
    }
}

internal sealed record DropReferenceGroup(int Episode, string Difficulty, IReadOnlyList<DropReference> Rows)
{
    public string Label => $"{Loc.T("Drops.Episode")} {Episode} · {Loc.T("Drops.Difficulty." + Difficulty)}";
    public string DifficultyColor => DropPresentation.DifficultyColor(Difficulty);
}

internal static class DropPresentation
{
    internal const int PageSize = 12;
    // Presentation only: keep the original fraction for identity and audit.
    internal static string FormatUnitRate(string fraction, bool french)
    {
        var parts = fraction.Split('/');
        if (parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long a)
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long b)
            || a <= 0 || b < a)
            return fraction;
        return FormatProbability(a, b, french);
    }
    // Multiply the exact rational, never the rounded 1/n display. Decimal
    // integer products stay exact for Int64 source fractions and DAR <= 100.
    internal static (decimal Numerator, decimal Denominator)? CalculateProbability(string fraction, int? dar)
    {
        if (dar is not int percent || percent is < 0 or > 100) return null;
        var parts = fraction.Split('/');
        if (parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long a)
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long b)
            || a <= 0 || b < a) return null;
        decimal numerator = (decimal)a * percent, denominator = (decimal)b * 100;
        decimal x = denominator, y = numerator;
        while (y != 0) { decimal remainder = x % y; x = y; y = remainder; }
        return (numerator / x, denominator / x);
    }
    internal static string FormatProbability(decimal numerator, decimal denominator, bool french)
    {
        if (numerator == 0) return french ? "0 %" : "0%";
        decimal scaled = denominator * 100;
        decimal remainder = scaled % numerator;
        decimal hundredths = (scaled - remainder) / numerator;
        // Round using the exact remainder, including at the half-cent boundary.
        if (remainder * 2 >= numerator) hundredths++;
        var culture = CultureInfo.GetCultureInfo(french ? "fr-FR" : "en-US");
        return (remainder != 0 ? "≈ " : "") + "1/" + (hundredths / 100).ToString("0.##", culture);
    }
    internal static string DifficultyColor(string difficulty) => difficulty switch
    {
        "Normal" => "#BDE8F2",
        "Hard" => "#8DDEA5",
        "VeryHard" => "#EBC886",
        "Ultimate" => "#C2A5F5",
        _ => "#ACC2D6"
    };
    internal static int ActiveFilterCount(int? episode, string? difficulty, string? section, string? query)
        => (episode.HasValue ? 1 : 0) + (!string.IsNullOrEmpty(difficulty) ? 1 : 0)
            + (!string.IsNullOrEmpty(section) ? 1 : 0) + (!string.IsNullOrWhiteSpace(query) ? 1 : 0);
    internal static readonly string[] Difficulties = { "Normal", "Hard", "VeryHard", "Ultimate" };
    internal static int SectionOrder(string id)
    {
        int index = Array.IndexOf(GameConstants.Sections, id);
        return index < 0 ? int.MaxValue : index;
    }
    internal static DropReference[] Filter(IEnumerable<DropReference> rows, int? episode = null,
        string? difficulty = null, string? section = null, string? query = null)
    {
        string text = query?.Trim() ?? "";
        return rows.Where(r => (!episode.HasValue || r.Episode == episode.Value)
            && (string.IsNullOrEmpty(difficulty) || r.Difficulty == difficulty)
            && (string.IsNullOrEmpty(section) || r.SectionId == section)
            && (text.Length == 0 || r.Source.Contains(text, StringComparison.OrdinalIgnoreCase)
                || r.EnemyName.Contains(text, StringComparison.OrdinalIgnoreCase)
                || r.SourceId.Contains(text, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(r => r.Episode).ThenBy(r => Array.IndexOf(Difficulties, r.Difficulty))
            .ThenBy(r => SectionOrder(r.SectionId)).ThenBy(r => r.SectionId, StringComparer.Ordinal)
            .ThenBy(r => r.Source, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.SourceId, StringComparer.Ordinal)
            .ThenBy(r => r.Fraction, StringComparer.Ordinal).ToArray();
    }
    internal static int PageCount(int count) => Math.Max(1, (count + PageSize - 1) / PageSize);
    internal static DropReferenceGroup[] Page(IReadOnlyList<DropReference> rows, int page) => rows
        .Skip(Math.Clamp(page, 0, PageCount(rows.Count) - 1) * PageSize).Take(PageSize)
        .GroupBy(r => (r.Episode, r.Difficulty))
        .Select(g => new DropReferenceGroup(g.Key.Episode, g.Key.Difficulty, g.ToArray())).ToArray();
}

internal sealed class DropReferences
{
    private readonly Dictionary<string, IReadOnlyList<DropReference>> _byItem;
    private readonly Dictionary<(string Source, int Episode, string Difficulty), IReadOnlyList<DropReference>> _byEnemy;
    internal bool Available { get; }
    internal int RawCount { get; }
    internal IReadOnlyList<DropReference> TechnicalRows { get; }
    internal int Count { get; }
    internal int ItemCount => _byItem.Count;
    internal static DropReferences Empty { get; } = new(Array.Empty<DropReference>(), false);
    private DropReferences(IEnumerable<DropReference> rows, bool available)
    {
        var all = rows.ToArray();
        RawCount = all.Length;
        // Filter by source identity, never by item, name, or fraction. Both
        // player indexes feed the encyclopedia, collection and farm matrix.
        var distinct = all.Distinct().ToArray();
        TechnicalRows = Array.AsReadOnly(distinct.Where(r => r.IsTechnical).ToArray());
        var unique = distinct.Where(r => !r.IsTechnical).ToArray();
        Count = unique.Length;
        Available = available;
        _byEnemy = unique.Where(x => !x.SourceId.StartsWith("Box-", StringComparison.Ordinal))
            .GroupBy(x => (x.SourceId, x.Episode, x.Difficulty))
            .ToDictionary(g => g.Key, g => (IReadOnlyList<DropReference>)Array.AsReadOnly(g
                .OrderBy(x => DropPresentation.SectionOrder(x.SectionId)).ThenBy(x => x.SectionId, StringComparer.Ordinal)
                .ThenBy(x => x.ItemId, StringComparer.Ordinal).ThenBy(x => x.Fraction, StringComparer.Ordinal).ToArray()));
        _byItem = unique.GroupBy(x => x.ItemId).ToDictionary(g => g.Key,
            g => (IReadOnlyList<DropReference>)Array.AsReadOnly(g.OrderBy(x => x.Episode)
                .ThenBy(x => Array.IndexOf(new[] { "Normal", "Hard", "VeryHard", "Ultimate" }, x.Difficulty))
                .ThenBy(x => x.SectionId, StringComparer.Ordinal).ThenBy(x => x.SourceId, StringComparer.Ordinal)
                .ThenBy(x => x.Fraction, StringComparer.Ordinal).ToArray()), StringComparer.Ordinal);
    }
    internal IReadOnlyList<DropReference> ForItem(string id) => EncyclopediaItemId.TryNormalize(id, out var key)
        && _byItem.TryGetValue(key, out var rows) ? rows : Array.Empty<DropReference>();

    internal IReadOnlyList<DropReference> ForEnemy(string id, int episode, string difficulty) =>
        _byEnemy.TryGetValue((id, episode, difficulty), out var rows) ? rows : Array.Empty<DropReference>();

    internal static DropReferences Load(string directory, EncyclopediaCatalog catalog)
    {
        try
        {
            using var drops = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "drops_standard.json")));
            using var enemies = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "enemies.json")));
            var definitions = enemies.RootElement.GetProperty("enemyDefinitions").EnumerateArray()
                .ToDictionary(x => x.GetProperty("id").GetString()!, x => (Normal: x.GetProperty("name").GetString()!,
                    Ultimate: x.GetProperty("ultimateName").GetString()!), StringComparer.Ordinal);
            var dar = DropDar.Load(directory);
            var rows = new List<DropReference>();
            foreach (var episode in drops.RootElement.GetProperty("Normal").EnumerateObject())
            {
                int number = episode.Name == "Episode1" ? 1 : episode.Name == "Episode2" ? 2 : 0;
                if (number == 0) continue;
                foreach (var difficulty in episode.Value.EnumerateObject())
                foreach (var section in difficulty.Value.EnumerateObject())
                foreach (var source in section.Value.EnumerateObject())
                foreach (var row in source.Value.EnumerateArray())
                {
                    if (row.GetArrayLength() != 3 || catalog.FindPacked(row[1].GetInt32()) is not { Placeholder: false } item)
                        throw new InvalidDataException("Invalid drop item reference.");
                    string fraction = row[0].GetString() ?? "";
                    // The GC data includes 7/2147483648; use Int64 for raw fractions.
                    var parts = fraction.Split('/');
                    if (parts.Length != 2 || !long.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long a) || !long.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long b) || a <= 0 || b < a)
                        throw new InvalidDataException("Invalid raw drop fraction.");
                    string name = source.Name;
                    if (!name.StartsWith("Box-", StringComparison.Ordinal))
                    {
                        if (!definitions.TryGetValue(name, out var enemy)) throw new InvalidDataException("Unknown enemy reference.");
                        name = difficulty.Name == "Ultimate" ? enemy.Ultimate : enemy.Normal;
                    }
                    rows.Add(new(item.Id, number, difficulty.Name, section.Name, source.Name, fraction, name, dar.Find(number, difficulty.Name, section.Name, source.Name)));
                }
            }
            return new DropReferences(rows, true);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or FormatException or OverflowException)
        {
            return Empty;
        }
    }
}

// common.json is a differential export: a missing DAR field inherits the entire
// map from the format-defined predecessor, not from an arbitrary neighboring table.
// Normal-mode lookup only. Never infer a rate for a missing enemy or missing table.
internal sealed class DropDar
{
    private readonly Dictionary<(string Table, string Source), int> _values = new();
    internal static DropDar Load(string directory)
    {
        var result = new DropDar();
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "common.json")));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return result;
            // newserv CommonItemSet::get_prev_table and Table::json define the
            // inheritance order. In Normal mode: previous Section ID at the same
            // difficulty, or (for Viridia) previous difficulty's Viridia.
            // Each episode starts from its own Normal/Viridia table.
            // https://github.com/fuzziqersoftware/newserv/blob/master/src/CommonItemSet.cc
            foreach (int episode in new[] { 1, 2 })
            {
                Dictionary<string, int>? previousViridia = null;
                foreach (string difficulty in DropPresentation.Difficulties)
                {
                    var predecessor = previousViridia;
                    foreach (string section in GameConstants.Sections)
                    {
                        string key = $"Ep{episode}:Normal:{difficulty}:{section}";
                        Dictionary<string, int>? resolved = null;
                        if (doc.RootElement.TryGetProperty(key, out var table) && table.ValueKind == JsonValueKind.Object)
                        {
                            if (table.TryGetProperty("EnemyTypeDropProbs", out var rates))
                            {
                                // An explicit map replaces its predecessor; it is not a per-enemy delta.
                                // Malformed maps break inheritance instead of silently using older data.
                                if (rates.ValueKind == JsonValueKind.Object)
                                {
                                    resolved = new Dictionary<string, int>(StringComparer.Ordinal);
                                    var seen = new HashSet<string>(StringComparer.Ordinal);
                                    foreach (var rate in rates.EnumerateObject())
                                    {
                                        if (!seen.Add(rate.Name)) { resolved.Remove(rate.Name); continue; }
                                        if (rate.Value.ValueKind == JsonValueKind.Number && rate.Value.TryGetInt32(out int value) && value is >= 0 and <= 100)
                                            resolved[rate.Name] = value;
                                    }
                                }
                            }
                            else resolved = predecessor;
                        }
                        if (resolved is not null)
                            foreach (var rate in resolved)
                                result._values[(key, rate.Key)] = rate.Value;
                        if (section == "Viridia") previousViridia = resolved;
                        predecessor = resolved;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return new DropDar();
        }
        return result;
    }
    internal int? Find(int episode, string difficulty, string section, string source)
        => !source.StartsWith("Box-", StringComparison.Ordinal) &&
            _values.TryGetValue(($"Ep{episode}:Normal:{difficulty}:{section}", source), out int value) ? value : null;
}
