using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services;

internal sealed record EnemyDefinition(string Id, string Name, string UltimateName, IReadOnlyList<int> Episodes,
    bool Rare, bool Boss, int? StatsIndex, int? ResistIndex)
{
    public string DisplayName(string difficulty) => difficulty == "Ultimate" ? UltimateName : Name;
}
internal sealed record EnemyParameters(IReadOnlyDictionary<string, int> Stats, IReadOnlyDictionary<string, int> Resistances);

internal sealed class EnemyCatalog
{
    // Episode II map selector and boss component. Keep their parameter records
    // accessible for diagnostics, without advertising separate farm targets.
    internal static bool IsTechnicalSource(int episode, string id) =>
        episode == 2 && id is "MERICARAND" or "BARBA_RAY_JOINT";

    public static readonly IReadOnlyList<string> Difficulties = Array.AsReadOnly(new[] { "Normal", "Hard", "VeryHard", "Ultimate" });
    public static readonly IReadOnlyList<string> Modes = Array.AsReadOnly(new[] { "Offline", "Online" });
    public static readonly IReadOnlyList<string> StatKeys = Array.AsReadOnly(new[] { "HP", "EXP", "ATP", "DFP", "ATA", "EVP", "MST", "LCK", "ESP" });
    public static readonly IReadOnlyList<string> ResistKeys = Array.AsReadOnly(new[] { "EFR", "EIC", "ETH", "ELT", "EDK" });
    private readonly Dictionary<(int Episode, string Mode, string Difficulty, int Index), EnemyParameters> _rows = new();
    public IReadOnlyList<EnemyDefinition> Definitions { get; }
    private EnemyCatalog(IEnumerable<EnemyDefinition> definitions) => Definitions = Array.AsReadOnly(definitions.ToArray());

    public static EnemyCatalog Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        static int? SingleIndex(JsonElement value) => value.GetArrayLength() == 1 ? value[0].GetInt32() : null;
        var definitions = root.GetProperty("enemyDefinitions").EnumerateArray().Select(e => new EnemyDefinition(
            e.GetProperty("id").GetString()!, e.GetProperty("name").GetString()!, e.GetProperty("ultimateName").GetString()!,
            Array.AsReadOnly(e.GetProperty("episodes").EnumerateArray().Select(v => v.GetInt32()).ToArray()),
            e.GetProperty("rare").GetBoolean(), e.GetProperty("boss").GetBoolean(),
            SingleIndex(e.GetProperty("statsIndexes")), SingleIndex(e.GetProperty("resistIndexes")))).ToArray();
        if (definitions.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count() != definitions.Length)
            throw new InvalidDataException("Duplicate enemy identity.");
        var result = new EnemyCatalog(definitions);
        var tables = root.GetProperty("tables");
        for (int ep = 1; ep <= 2; ep++)
        foreach (var mode in Modes)
        {
            if (!tables.TryGetProperty($"Ep{ep}:{mode}", out var context)) continue;
            foreach (var difficulty in Difficulties)
            {
                if (!context.TryGetProperty(difficulty, out var rows)) continue;
                foreach (var row in rows.EnumerateArray())
                {
                    var index = row.GetProperty("index").GetInt32();
                    result._rows.Add((ep, mode, difficulty, index), new EnemyParameters(
                        ReadFields(row, "stats", StatKeys), ReadFields(row, "resist", ResistKeys)));
                }
            }
        }
        return result;
    }

    private static IReadOnlyDictionary<string, int> ReadFields(JsonElement row, string property, IEnumerable<string> keys)
    {
        var values = new Dictionary<string, int>(StringComparer.Ordinal);
        if (row.TryGetProperty(property, out var part) && part.ValueKind == JsonValueKind.Object)
            foreach (var key in keys)
                if (part.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n)) values.Add(key, n);
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(values);
    }

    // Navigation order, not an exhaustive spawn-location table (quests may reuse enemies).
    private static readonly (string Zone, string Ids)[] EpisodeOneZones =
    {
        ("Forest", "BOOMA GOBOOMA GIGOBOOMA RAG_RAPPY AL_RAPPY MONEST MOTHMANT SAVAGE_WOLF BARBAROUS_WOLF HILDEBEAR HILDEBLUE DRAGON"),
        ("Caves", "EVIL_SHARK PAL_SHARK GUIL_SHARK POISON_LILY NAR_LILY GRASS_ASSASSIN NANO_DRAGON POFUILLY_SLIME POUILLY_SLIME PAN_ARMS MIGIUM HIDOOM DE_ROL_LE"),
        ("Mines", "GILLCHIC DUBCHIC CANADINE CANADINE_GROUP CANANE SINOW_BEAT SINOW_GOLD GARANZ VOL_OPT_1 VOL_OPT_2"),
        ("Ruins", "DIMENIAN LA_DIMENIAN SO_DIMENIAN DELSABER CLAW BULCLAW BULK DARK_BELRA DARK_GUNNER DEATH_GUNNER CHAOS_SORCERER CHAOS_BRINGER DARK_FALZ_1 DARK_FALZ_2 DARK_FALZ_3"),
    };
    private static readonly (string Zone, string Ids)[] EpisodeTwoZones =
    {
        ("Temple", "DIMENIAN LA_DIMENIAN SO_DIMENIAN RAG_RAPPY LOVE_RAPPY SAINT_RAPPY HALLO_RAPPY EGG_RAPPY POISON_LILY NAR_LILY MONEST MOTHMANT HILDEBEAR HILDEBLUE GRASS_ASSASSIN DARK_BELRA BARBA_RAY"),
        ("Spaceship", "GILLCHIC DUBCHIC SAVAGE_WOLF BARBAROUS_WOLF PAN_ARMS HIDOOM MIGIUM DELSABER GARANZ CHAOS_SORCERER GOL_DRAGON"),
        ("CentralControl", "MERILLIA MERILTAS GEE UL_GIBBON ZOL_GIBBON SINOW_BERILL SINOW_SPIGELL MERICAROL MERIKLE MERICUS GIBBLES GI_GUE GAL_GRYPHON"),
        ("Seabed", "DOLMOLM DOLMDARL RECOBOX RECON SINOW_ZOA SINOW_ZELE MORFOS DELDEPTH DELBITER OLGA_FLOW_1 OLGA_FLOW_2"),
        ("Tower", "DEL_LILY ILL_GILL EPSILON"),
    };
    public const string OtherZone = "Other";
    private static (string Zone, string Ids)[] Zones(int episode) => episode == 1 ? EpisodeOneZones : episode == 2 ? EpisodeTwoZones : Array.Empty<(string, string)>();
    private static Dictionary<string, (string Zone, int Order)> BuildOrder(int episode)
    {
        var result = new Dictionary<string, (string Zone, int Order)>(StringComparer.Ordinal);
        int order = 0;
        foreach (var group in Zones(episode))
            foreach (var id in group.Ids.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                result.Add(id, (group.Zone, order++));
        return result;
    }
    private static readonly Dictionary<string, (string Zone, int Order)> EpisodeOneOrder = BuildOrder(1);
    private static readonly Dictionary<string, (string Zone, int Order)> EpisodeTwoOrder = BuildOrder(2);
    private static Dictionary<string, (string Zone, int Order)> Order(int episode) => episode == 1 ? EpisodeOneOrder : EpisodeTwoOrder;
    public string ZoneFor(EnemyDefinition enemy, int episode) => enemy.Episodes.Contains(episode) && Order(episode).TryGetValue(enemy.Id, out var item) ? item.Zone : OtherZone;

    public IReadOnlyList<EnemyDefinition> Browse(int episode, string difficulty, string? query)
    {
        var q = query?.Trim() ?? "";
        var order = Order(episode);
        return Definitions.Where(e => e.Episodes.Contains(episode) && !IsTechnicalSource(episode, e.Id) &&
            (e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || e.UltimateName.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(e => order.TryGetValue(e.Id, out var item) ? item.Order : int.MaxValue)
            .ThenBy(e => e.DisplayName(difficulty), StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Id, StringComparer.Ordinal).ToArray();
    }

    // Compare the three damage elements only. Grants and Megid are separate mechanics.
    // Null means the comparison is incomplete; zero is a valid resistance.
    public IReadOnlyList<string>? WeakestElements(EnemyDefinition enemy, int episode, string mode, string difficulty)
    {
        return WeakestElements(Value(enemy, episode, mode, difficulty, "EFR", true),
            Value(enemy, episode, mode, difficulty, "EIC", true), Value(enemy, episode, mode, difficulty, "ETH", true));
    }

    internal static IReadOnlyList<string>? WeakestElements(int? fire, int? ice, int? thunder)
    {
        if (fire is not int f || ice is not int i || thunder is not int t) return null;
        int minimum = Math.Min(f, Math.Min(i, t));
        var result = new List<string>(3);
        if (f == minimum) result.Add("EFR");
        if (i == minimum) result.Add("EIC");
        if (t == minimum) result.Add("ETH");
        return result.AsReadOnly();
    }

    public int? Value(EnemyDefinition enemy, int episode, string mode, string difficulty, string field, bool resistance = false)
    {
        if (!enemy.Episodes.Contains(episode)) return null;
        var index = resistance ? enemy.ResistIndex : enemy.StatsIndex;
        if (index is not int i || !_rows.TryGetValue((episode, mode, difficulty, i), out var row)) return null;
        var values = resistance ? row.Resistances : row.Stats;
        return values.TryGetValue(field, out int value) ? value : null;
    }
}
