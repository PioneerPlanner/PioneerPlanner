using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services;

internal enum ShopKind { Weapon, Armor, Shield, Unit, Consumable, Disk }
internal readonly record struct ShopRange(int Low, int High)
{
    internal bool Includes(int n) => n >= Low && n <= High;
    public override string ToString() => Low == High ? Low.ToString() : $"{Low}–{High}";
}

internal sealed record ShopOffer(string Id, ShopKind Kind, ShopRange[] Levels, bool Active,
    bool Fixed, ShopRange? DiskLevels, ShopRange? Grind, ShopRange? Price);

// Local retail tables. Availability means a possible inventory entry, not a
// probability of finding it on a visit. No writes or dependency on a player save.
internal sealed class ShopCatalog
{
    private static readonly string[] WeaponFiles = { "normal", "hard", "veryhard", "ultimate" };
    private static readonly int[] Family = { 1, 3, 2, 5, 4, 6, 7, 8, 9 };
    private static readonly int[] Favored = { 9, 7, 2, 4, 8, 10, -1, 3, -1, 5 };
    private static readonly string[] Tools = {
        "030000","030001","030002","030100","030101","030102","030600","030601",
        "030300","030400","030500","030700","030800","030900","030A00"
    };
    // Index in ToolRandom is different from the technique ID in ItemPMT.
    private static readonly int[] DiskIds = { 0,3,6,15,16,13,10,11,12,1,4,7,14,17,2,5,8 };
    private static readonly int[] Basic = { 1, 11, 26, 43, 61 };
    private static readonly int[] Ultimate = { 1, 11, 26, 43, 61, 100, 151 };
    private static readonly int[] Recovery = { 1, 11, 26, 45, 61, 100 };
    private static readonly int[] GrindStarts = { 1, 4, 11, 26, 41, 56 };
    private readonly Dictionary<(ShopKind, int, int), List<Entry>> _lists = new();
    private readonly Dictionary<int, (ShopRange[] Normal, ShopRange[] Favored)> _grinds = new();
    private readonly Func<string, JsonElement?> _parameters;
    private readonly HashSet<(int Difficulty, int Section, int Tier)> _irregular = new();

    private sealed record Entry(string Id, ShopRange Levels, bool Fixed = false, int FamilyId = 0,
        int Divisor = 0, ShopRange? Disk = null);
    private ShopCatalog(Func<string, JsonElement?> parameters) => _parameters = parameters;

    internal static ShopCatalog Load(string folder, Func<string, JsonElement?> parameters)
    {
        var result = new ShopCatalog(parameters);
        for (int d = 0; d < WeaponFiles.Length; d++)
            Read($"shop_weapons_{WeaponFiles[d]}.json", root => result.ReadWeapons(root, d));
        Read("shop_armor.json", result.ReadDefense);
        Read("shop_tools.json", result.ReadTools);
        return result;

        void Read(string file, Action<JsonElement> parse)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, file)));
                parse(doc.RootElement);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
            {
                // Commit only fully validated files. The view identifies the missing source.
            }
        }
    }

    private static (ShopKind, int, int) Key(ShopKind kind, int difficulty, int section) => kind switch
    {
        ShopKind.Weapon => (kind, difficulty, section),
        ShopKind.Armor or ShopKind.Shield => (kind, difficulty == 3 ? 3 : 0, 0),
        _ => (kind, 0, 0)
    };

    internal static string FileFor(ShopKind kind, int difficulty) => kind switch
    {
        ShopKind.Weapon => $"shop_weapons_{WeaponFiles[difficulty]}.json",
        ShopKind.Disk or ShopKind.Consumable => "shop_tools.json",
        _ => "shop_armor.json"
    };
    internal ShopKind? FindKind(string id) => _lists
        .Where(pair => pair.Value.Any(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase)))
        .Select(pair => (ShopKind?)pair.Key.Item1).FirstOrDefault();

    // Prefer the current section and context; otherwise select a real offer.
    internal (int Difficulty, int Section, int Level)? FindOfferContext(
        string id, ShopKind kind, int difficulty, int section, int level)
    {
        var sections = Enumerable.Range(0, 10).OrderBy(n => n == section ? 0 : 1);
        var difficulties = Enumerable.Range(0, 4).OrderBy(n => n == difficulty ? 0 : 1);
        foreach (int sid in sections)
        foreach (int diff in difficulties)
        {
            if (!_lists.TryGetValue(Key(kind, diff, sid), out var entries)) continue;
            var matches = entries.Where(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0) continue;
            int selected = matches.Any(e => e.Levels.Includes(level)) ? level : matches.Min(e => e.Levels.Low);
            return (diff, sid, selected);
        }
        return null;
    }

    internal bool HasData(ShopKind kind, int difficulty, int section) => _lists.ContainsKey(Key(kind, difficulty, section));
    internal bool IrregularWeights(int level, int difficulty, int section) =>
        _irregular.Contains((difficulty, section, Tier(difficulty == 3 ? Ultimate : Basic, level)));

    private static int Tier(int[] starts, int level) => Array.FindLastIndex(starts, n => n <= level);
    private static ShopRange Band(int[] starts, int index) =>
        new(starts[index], index + 1 == starts.Length ? 200 : starts[index + 1] - 1);

    internal IReadOnlyList<ShopOffer> Query(ShopKind kind, int level, int difficulty, int section, bool allLevels = false)
    {
        if (level is < 1 or > 200 || difficulty is < 0 or > 3 || section is < 0 or > 9)
            throw new ArgumentOutOfRangeException(nameof(level), "Invalid shop context.");
        if (!_lists.TryGetValue(Key(kind, difficulty, section), out var entries))
            throw new InvalidDataException(FileFor(kind, difficulty));
        var offers = new List<ShopOffer>();
        foreach (var group in entries.GroupBy(x => x.Id))
        {
            var current = group.FirstOrDefault(e => e.Levels.Includes(level));
            if (current == null && !allLevels) continue;
            var ranges = new List<ShopRange>();
            foreach (var e in group.OrderBy(x => x.Levels.Low))
            {
                if (ranges.Count > 0 && ranges[^1].High + 1 >= e.Levels.Low)
                    ranges[^1] = new(ranges[^1].Low, Math.Max(ranges[^1].High, e.Levels.High));
                else ranges.Add(e.Levels);
            }
            ShopRange? disk = null, grind = null, price = null;
            if (current != null)
            {
                var parameters = _parameters(group.Key);
                if (kind == ShopKind.Disk)
                {
                    if (current.Divisor > 0)
                    {
                        int n = Math.Clamp(Math.Min(level, 99) / current.Divisor, 1, 15);
                        disk = new(n, n);
                    }
                    else disk = current.Disk;
                }
                if (kind == ShopKind.Weapon && Parameter(parameters, "MaxGrind") is int cap)
                {
                    var pair = _grinds[difficulty];
                    var table = current.FamilyId == Favored[section] ? pair.Favored : pair.Normal;
                    var r = table[Tier(GrindStarts, level)];
                    grind = new(Math.Min(r.Low, cap), Math.Min(r.High, cap));
                }
                if ((kind is ShopKind.Consumable or ShopKind.Disk) && Parameter(parameters, "Cost") is int unitCost && unitCost > 0)
                    price = new(unitCost * (disk?.Low ?? 1), unitCost * (disk?.High ?? 1));
            }
            offers.Add(new(group.Key, kind, ranges.ToArray(), current != null, current?.Fixed == true, disk, grind, price));
        }
        return offers;
    }

    private static int? Parameter(JsonElement? parameters, string key) =>
        parameters is JsonElement p && p.ValueKind == JsonValueKind.Object && p.TryGetProperty(key, out var value)
        && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n is >= 0 and <= 1000000 ? n : null;

    private static int Number(JsonElement e, int maximum)
    {
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n) && n >= 0 && n <= maximum) return n;
        throw new InvalidDataException();
    }

    private static JsonElement Field(JsonElement root, string key)
    {
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count(p => p.NameEquals(key)) != 1)
            throw new InvalidDataException(key);
        return root.GetProperty(key);
    }
    private static JsonElement Rows(JsonElement a, int size)
    {
        if (a.ValueKind != JsonValueKind.Array || a.GetArrayLength() != size) throw new InvalidDataException();
        return a;
    }
    private static List<int> Positive(JsonElement row, int maxId, out int sum)
    {
        var ids = new HashSet<int>();
        var result = new List<int>();
        sum = 0;
        foreach (var p in row.EnumerateArray())
        {
            Rows(p, 2);
            int id = Number(p[0], maxId), weight = Number(p[1], 100);
            if (!ids.Add(id)) throw new InvalidDataException();
            sum += weight;
            if (weight > 0) result.Add(id);
        }
        return result;
    }

    private static ShopRange[] Grinds(JsonElement root, string name)
    {
        return Rows(Field(root, name), GrindStarts.Length).EnumerateArray().Select(e =>
        {
            Rows(e, 2);
            int lo = Number(e[0], 255), hi = Number(e[1], 255);
            if (hi < lo) throw new InvalidDataException();
            return new ShopRange(lo, hi);
        }).ToArray();
    }

    private void ReadWeapons(JsonElement root, int difficulty)
    {
        var starts = difficulty == 3 ? Ultimate : Basic;
        var tiers = Rows(Field(root, "WeaponTypeWeightTables"), starts.Length);
        var bySection = GameConstants.Sections.Select(_ => new List<Entry>()).ToArray();
        var irregular = new List<(int, int, int)>();
        for (int i = 0; i < starts.Length; i++)
        {
            var sections = Rows(tiers[i], bySection.Length);
            for (int s = 0; s < bySection.Length; s++)
            {
                var candidates = Positive(sections[s], 58, out int total);
                if (total == 0) throw new InvalidDataException();
                if (total != 100) irregular.Add((difficulty, s, i));
                foreach (int id in candidates)
                {
                    // Slots 57 and 58 have zero weight throughout the retail tables.
                    // Do not assign a generic weapon to a modified special slot.
                    if (id > 56) throw new InvalidDataException();
                    int family = id < 45 ? Family[id / 5] : 10 + (id - 45) / 4;
                    int rank = id < 45 ? id % 5 : (id - 45) % 4;
                    bySection[s].Add(new($"00{family:X2}{rank:X2}", Band(starts, i), FamilyId: family));
                }
            }
        }
        _grinds[difficulty] = (Grinds(root, "DefaultGrindRangeTable"), Grinds(root, "FavoredGrindRangeTable"));
        _irregular.UnionWith(irregular);
        for (int s = 0; s < bySection.Length; s++) _lists[(ShopKind.Weapon, difficulty, s)] = bySection[s];
    }

    private void ReadDefense(JsonElement root)
    {
        var pending = new Dictionary<(ShopKind, int, int), List<Entry>>();
        foreach (var (kind, prefix, key, count) in new[] {
            (ShopKind.Armor, "0101", "ArmorTable", 21), (ShopKind.Shield, "0102", "ShieldTable", 18),
            (ShopKind.Unit, "0103", "UnitTable", 26) })
        {
            var rows = Rows(Field(root, key), Basic.Length);
            foreach (int difficulty in kind == ShopKind.Unit ? new[] { 0 } : new[] { 0, 3 })
            {
                var starts = difficulty == 3 ? Ultimate : Basic;
                var list = new List<Entry>();
                for (int i = 0; i < starts.Length; i++)
                {
                    var row = Rows(rows[Math.Min(i, 4)], count);
                    var ids = Positive(row, kind == ShopKind.Unit ? 67 : count - 1, out int total);
                    if (total != (kind == ShopKind.Unit && i == 0 ? 0 : 100)) throw new InvalidDataException();
                    int shift = starts[i] >= 151 ? 3 : starts[i] >= 100 ? 2 : 0;
                    foreach (int id in ids) list.Add(new($"{prefix}{id + shift:X2}", Band(starts, i)));
                }
                pending[(kind, difficulty, 0)] = list;
            }
        }
        foreach (var pair in pending) _lists[pair.Key] = pair.Value;
    }

    private void ReadTools(JsonElement root)
    {
        var fixedRows = Rows(Field(root, "CommonRecoveryTable"), Recovery.Length);
        var randomRows = Rows(Field(root, "RareRecoveryTable"), Basic.Length);
        var diskRows = Rows(Field(root, "TechDiskTable"), Basic.Length);
        var levelRows = Rows(Field(root, "TechDiskLevelTable"), Basic.Length);
        var supplies = new List<Entry>();
        var disks = new List<Entry>();
        for (int i = 0; i < Recovery.Length; i++)
        {
            foreach (var v in Rows(fixedRows[i], 11).EnumerateArray())
            {
                int id = Number(v, 15);
                if (id != 15) supplies.Add(new(Tools[id], Band(Recovery, i), Fixed: true));
            }
        }
        for (int i = 0; i < Basic.Length; i++)
        {
            var rare = Positive(Rows(randomRows[i], 7), 15, out int sum);
            if (sum != 100) throw new InvalidDataException();
            foreach (int id in rare)
                if (id != 15 && i > 0) supplies.Add(new(Tools[id], Band(Basic, i)));
            var picks = Positive(Rows(diskRows[i], DiskIds.Length), DiskIds.Length - 1, out int diskSum);
            if (diskSum != 100) throw new InvalidDataException();
            var levels = Rows(levelRows[i], DiskIds.Length);
            foreach (int id in picks)
            {
                string code = $"0302{DiskIds[id]:X2}";
                var spec = levels[id];
                int keys = spec.EnumerateObject().Count();
                if (keys == 0) disks.Add(new(code, Band(Basic, i), Disk: new ShopRange(1, 1)));
                else if (keys == 1)
                {
                    int divisor = Number(Field(spec, "PlayerLevelDivisor"), 255);
                    if (divisor == 0) throw new InvalidDataException();
                    disks.Add(new(code, Band(Basic, i), Divisor: divisor));
                }
                else if (keys == 2)
                {
                    int lo = Number(Field(spec, "MinLevel"), 15), hi = Number(Field(spec, "MaxLevel"), 15);
                    if (lo < 1 || hi < lo) throw new InvalidDataException();
                    disks.Add(new(code, Band(Basic, i), Disk: new ShopRange(lo, hi)));
                }
                else throw new InvalidDataException();
            }
        }
        _lists[(ShopKind.Consumable, 0, 0)] = supplies;
        _lists[(ShopKind.Disk, 0, 0)] = disks;
    }
}
