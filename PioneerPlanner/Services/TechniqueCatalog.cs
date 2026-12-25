using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services;

internal enum TechniqueFamily { Simple, Intermediate, Advanced, Special, Healing, Support }
internal enum TechniqueElement { Fire, Ice, Lightning, Light, Dark, None }

internal sealed record TechniqueDefinition(int Id, string Name, TechniqueFamily Family, TechniqueElement Element, int MaxDiskLevel)
{
    internal string DiskId => $"0302{Id:X2}";
}

internal enum TechniqueSourceState { Unknown, Unavailable, Available }
internal readonly record struct TechniqueSource(TechniqueSourceState State, int Minimum = 0, int Maximum = 0)
{
    internal bool Contains(int level) => State == TechniqueSourceState.Available && level >= Minimum && level <= Maximum;
}

// Read-only references from the GameCube dataset already used by the app.
// Keep internal technique numbers and zero-based disk levels separate from display values.
internal sealed class TechniqueCatalog
{
    internal static readonly IReadOnlyList<TechniqueDefinition> Definitions = Array.AsReadOnly(new TechniqueDefinition[]
    {
        new TechniqueDefinition(0, "Foie", TechniqueFamily.Simple, TechniqueElement.Fire, 30),
        new(1, "Gifoie", TechniqueFamily.Intermediate, TechniqueElement.Fire, 30),
        new(2, "Rafoie", TechniqueFamily.Advanced, TechniqueElement.Fire, 30),
        new(3, "Barta", TechniqueFamily.Simple, TechniqueElement.Ice, 30),
        new(4, "Gibarta", TechniqueFamily.Intermediate, TechniqueElement.Ice, 30),
        new(5, "Rabarta", TechniqueFamily.Advanced, TechniqueElement.Ice, 30),
        new(6, "Zonde", TechniqueFamily.Simple, TechniqueElement.Lightning, 30),
        new(7, "Gizonde", TechniqueFamily.Intermediate, TechniqueElement.Lightning, 30),
        new(8, "Razonde", TechniqueFamily.Advanced, TechniqueElement.Lightning, 30),
        new(9, "Grants", TechniqueFamily.Special, TechniqueElement.Light, 30),
        new(10, "Deband", TechniqueFamily.Support, TechniqueElement.None, 30),
        new(11, "Jellen", TechniqueFamily.Support, TechniqueElement.None, 30),
        new(12, "Zalure", TechniqueFamily.Support, TechniqueElement.None, 30),
        new(13, "Shifta", TechniqueFamily.Support, TechniqueElement.None, 30),
        new(14, "Ryuker", TechniqueFamily.Support, TechniqueElement.None, 1),
        new(15, "Resta", TechniqueFamily.Healing, TechniqueElement.None, 30),
        new(16, "Anti", TechniqueFamily.Healing, TechniqueElement.None, 7),
        new(17, "Reverser", TechniqueFamily.Healing, TechniqueElement.None, 1),
        new(18, "Megid", TechniqueFamily.Special, TechniqueElement.Dark, 30)
    });

    internal static readonly string[] Difficulties = { "Normal", "Hard", "VeryHard", "Ultimate" };
    // These are drop-table modes, not a claim about special quests or private-server overrides.
    internal static readonly string[] Modes = { "Solo", "Normal" };
    private const int Areas = 10;
    private readonly Dictionary<(int Tech, string Class), int> _caps = new();
    private readonly Dictionary<(int Episode, string Mode, string Difficulty, string Section), Table> _tables = new();
    private sealed record Table(int?[,]? Weights, RawRange?[,]? Ranges);
    private readonly record struct RawRange(int Min, int Max);

    internal static TechniqueCatalog Load(string folder)
    {
        var result = new TechniqueCatalog();
        ReadFile("items.json", result.ReadCaps);
        ReadFile("common.json", result.ReadTables);
        return result;

        void ReadFile(string name, Action<JsonElement> read)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, name)));
                read(doc.RootElement);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Both inputs are independent. Missing data remains unknown; the static list stays available.
            }
        }
    }

    private static bool Field(JsonElement obj, string name, out JsonElement value)
    {
        value = default;
        if (obj.ValueKind != JsonValueKind.Object) return false;
        // Reject ambiguous keys. Returning false for duplicates would allow an invalid
        // explicit table to inherit silently, so return true with an undefined value.
        bool found = false;
        foreach (var p in obj.EnumerateObject())
        {
            if (p.Name != name) continue;
            if (found) { value = default; return true; }
            found = true; value = p.Value;
        }
        return found;
    }

    private static JsonElement Get(JsonElement obj, string name) =>
        Field(obj, name, out var value) ? value : default;

    private static int? Byte(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int n) && n is >= 0 and <= 255 ? n : null;

    internal void ReadCaps(JsonElement root)
    {
        _caps.Clear();
        var caps = Get(root, "MaxTechLevels");
        foreach (var tech in Definitions)
        {
            var row = Get(caps, tech.Name);
            foreach (string name in GameConstants.Classes)
            {
                int? raw = Byte(Get(row, name));
                if (raw == 255) _caps[(tech.Id, name)] = 0; // explicitly forbidden
                else if (raw is int n && n < tech.MaxDiskLevel) _caps[(tech.Id, name)] = n + 1;
            }
        }
    }

    // 0 = forbidden, null = unknown, 1..30 = ordinary learned level cap (no unit boost).
    internal int? MaxLevel(int tech, string className) =>
        _caps.TryGetValue((tech, className), out var value) ? value : null;

    internal void ReadTables(JsonElement root)
    {
        _tables.Clear();
        // newserv differential format: each section inherits the previous section in
        // game ID order. Viridia inherits the preceding difficulty's Viridia;
        // Solo/Normal/Viridia inherits Normal/Normal/Viridia in the same episode.
        // An explicitly malformed field breaks inheritance of that field.
        foreach (int episode in new[] { 1, 2 })
        foreach (string mode in new[] { "Normal", "Solo" })
        {
            Table? previousViridia = mode == "Solo"
                ? _tables.GetValueOrDefault((episode, "Normal", "Normal", "Viridia")) : null;
            foreach (string difficulty in Difficulties)
            {
                var predecessor = previousViridia;
                foreach (string section in GameConstants.Sections)
                {
                    var row = Get(root, $"Ep{episode}:{mode}:{difficulty}:{section}");
                    Table? resolved = null;
                    if (row.ValueKind == JsonValueKind.Object)
                    {
                        var weights = Field(row, "TechniqueIndexProbTable", out var w)
                            ? ParseGrid<int>(w, Byte) : predecessor?.Weights;
                        var ranges = Field(row, "TechniqueLevelRanges", out var r)
                            ? ParseGrid<RawRange>(r, ParseRange) : predecessor?.Ranges;
                        resolved = new Table(weights, ranges);
                        _tables[(episode, mode, difficulty, section)] = resolved;
                    }
                    if (section == "Viridia") previousViridia = resolved;
                    predecessor = resolved;
                }
            }
        }
    }

    private static T?[,]? ParseGrid<T>(JsonElement table, Func<JsonElement, T?> cell) where T : struct
    {
        if (table.ValueKind != JsonValueKind.Array || table.GetArrayLength() != Definitions.Count) return null;
        var result = new T?[Definitions.Count, Areas];
        for (int tech = 0; tech < Definitions.Count; tech++)
        {
            var row = table[tech];
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != Areas) continue;
            for (int area = 0; area < Areas; area++) result[tech, area] = cell(row[area]);
        }
        return result;
    }

    private static RawRange? ParseRange(JsonElement value)
    {
        // The export represents equal minimum/maximum as a single number.
        if (Byte(value) is int single) return new RawRange(single, single);
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 2 &&
            Byte(value[0]) is int min && Byte(value[1]) is int max)
            return new RawRange(min, max);
        return null;
    }

    internal TechniqueSource Source(int tech, int episode, string mode, string difficulty, string section, int area)
    {
        if (tech < 0 || tech >= Definitions.Count || area < 0 || area >= Areas ||
            !_tables.TryGetValue((episode, mode, difficulty, section), out var table))
            return new(TechniqueSourceState.Unknown);
        int? weight = table.Weights?[tech, area];
        if (weight == 0) return new(TechniqueSourceState.Unavailable);
        if (!weight.HasValue || table.Ranges?[tech, area] is not RawRange range)
            return new(TechniqueSourceState.Unknown);
        if (range.Min == 255 || range.Max == 255 || range.Max < range.Min)
            return new(TechniqueSourceState.Unavailable);
        if (range.Max >= Definitions[tech].MaxDiskLevel)
            return new(TechniqueSourceState.Unknown);
        return new(TechniqueSourceState.Available, range.Min + 1, range.Max + 1);
    }

    // Conditional probability given a common technique-disk generation attempt.
    // The total is the actual column sum, not a hard-coded 1000.
    // targetLevel == 0 means any valid level. Unknown inputs stay unknown.
    internal double? DiskChance(int tech, int episode, string mode, string difficulty, string section, int area, int targetLevel = 0)
    {
        if (targetLevel < 0 || tech < 0 || tech >= Definitions.Count || area < 0 || area >= Areas ||
            !_tables.TryGetValue((episode, mode, difficulty, section), out var table))
            return null;
        var weights = table.Weights;
        if (weights == null) return null;
        int total = 0;
        for (int i = 0; i < Definitions.Count; i++)
        {
            if (weights[i, area] is not int weight) return null;
            total += weight;
        }
        if (total == 0) return null;
        var source = Source(tech, episode, mode, difficulty, section, area);
        if (source.State == TechniqueSourceState.Unknown) return null;
        if (source.State == TechniqueSourceState.Unavailable || (targetLevel > 0 && !source.Contains(targetLevel))) return 0;
        double chance = (double)weights[tech, area].GetValueOrDefault() / total;
        return targetLevel == 0 ? chance : chance / (source.Maximum - source.Minimum + 1);
    }

    // The published GC corpus has identical disk tables for all ten IDs.
    // If a future replacement dataset disagrees, do not silently show Viridia as universal.
    internal TechniqueSource CommonSource(int tech, int episode, string mode, string difficulty, int area)
    {
        var first = Source(tech, episode, mode, difficulty, GameConstants.Sections[0], area);
        return GameConstants.Sections.All(section => Source(tech, episode, mode, difficulty, section, area) == first)
            ? first : new(TechniqueSourceState.Unknown);
    }

    internal double? CommonDiskChance(int tech, int episode, string mode, string difficulty, int area, int targetLevel = 0)
    {
        if (CommonSource(tech, episode, mode, difficulty, area).State == TechniqueSourceState.Unknown) return null;
        var first = DiskChance(tech, episode, mode, difficulty, GameConstants.Sections[0], area, targetLevel);
        return GameConstants.Sections.All(section => DiskChance(tech, episode, mode, difficulty, section, area, targetLevel) == first)
            ? first : null;
    }

    // Ordered normalized drop columns (not literal in-game floor IDs).
    // CCA/Seaside and Tower/Seabed Lower share columns; the view labels this
    // reference, not a guaranteed quest or boss-specific drop.
    internal static readonly IReadOnlyList<string> Episode1Areas = Array.AsReadOnly(new[]
    {
        "Forest1", "Forest2", "Cave1", "Cave2", "Cave3", "Mine1", "Mine2", "Ruins1", "Ruins2", "Ruins3"
    });
    internal static readonly IReadOnlyList<string> Episode2Areas = Array.AsReadOnly(new[]
    {
        "TempleAlpha", "TempleBeta", "SpaceshipAlpha", "SpaceshipBeta", "JungleNorth", "JungleSouth",
        "Mountain", "Seaside", "SeabedUpper", "SeabedLower"
    });
}
