using System.Text.Json;
using PioneerPlanner.Services;

int checks = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception("FAIL: " + message);
    checks++;
}
void CheckCell(TechniqueCatalog c, int tech, int ep, string mode, string diff, string section, int area,
    TechniqueSourceState expected, int min = 0, int max = 0)
{
    var cell = c.Source(tech, ep, mode, diff, section, area);
    Check(cell.State == expected && cell.Minimum == min && cell.Maximum == max,
        $"{tech}/{ep}/{mode}/{diff}/{section}/{area}: {cell}; expected {expected} {min}-{max}");
}
var catalog = new TechniqueCatalog();
Check(TechniqueCatalog.Definitions.Select(x => x.Id).SequenceEqual(Enumerable.Range(0, 19)), "canonical technique IDs");
Check(TechniqueCatalog.Definitions[14].Name == "Ryuker" && TechniqueCatalog.Definitions[18].DiskId == "030212", "disk code");
Check(catalog.MaxLevel(0, "HUmar") == null, "missing caps unknown");
using (var caps = JsonDocument.Parse("""{"MaxTechLevels":{"Foie":{"HUmar":14,"HUcast":255,"FOmar":29,"RAmar":0,"RAmarl":30},"Anti":{"HUmar":4,"FOmar":6,"FOmarl":7},"Ryuker":{"HUmar":0,"HUnewearl":1},"Grants":{"FOmar":29,"FOmar":14}}}"""))
    catalog.ReadCaps(caps.RootElement);
Check(catalog.MaxLevel(0, "HUmar") == 15, "zero-based cap");
Check(catalog.MaxLevel(0, "HUcast") == 0, "forbidden marker");
Check(catalog.MaxLevel(0, "FOmar") == 30, "max 30");
Check(catalog.MaxLevel(0, "RAmar") == 1, "raw zero is learnable");
Check(catalog.MaxLevel(0, "RAmarl") == null, "out-of-range cap");
Check(catalog.MaxLevel(16, "HUmar") == 5 && catalog.MaxLevel(16, "FOmar") == 7, "Anti caps");
Check(catalog.MaxLevel(16, "FOmarl") == null, "Anti invalid level");
Check(catalog.MaxLevel(14, "HUmar") == 1 && catalog.MaxLevel(14, "HUnewearl") == null, "Ryuker single level");
Check(catalog.MaxLevel(9, "FOmar") == null, "ambiguous cap");
Check(catalog.MaxLevel(0, "missing") == null, "unknown class");
object?[][] Matrix(object? value) => Enumerable.Range(0, 19).Select(_ => Enumerable.Repeat(value, 10).ToArray()).ToArray();
var weights = Matrix(17);
var ranges = Matrix(0);
ranges[0][1] = new[] {2, 4};
ranges[0][2] = 255;
ranges[0][3] = new[] {2, 1};
ranges[0][4] = "invalid";
ranges[0][5] = 29;
ranges[0][6] = 30;
ranges[16][0] = new[] {0, 6};
ranges[16][1] = new[] {0, 7};
ranges[14][0] = 0;
ranges[14][1] = 1;
weights[0][7] = 0;
weights[0][8] = "invalid";
var nextRanges = Matrix(2);
var rows = new Dictionary<string, object?>
{
    ["Ep1:Normal:Normal:Viridia"] = new { TechniqueIndexProbTable = weights, TechniqueLevelRanges = ranges },
    ["Ep1:Normal:Normal:Greennill"] = new { TechniqueLevelRanges = nextRanges },
    ["Ep1:Normal:Normal:Skyly"] = new Dictionary<string, object?>(),
    ["Ep1:Normal:Normal:Bluefull"] = new { TechniqueLevelRanges = "invalid" },
    ["Ep1:Normal:Normal:Purplenum"] = new Dictionary<string, object?>(),
    ["Ep1:Normal:Hard:Viridia"] = new Dictionary<string, object?>(),
    ["Ep1:Solo:Normal:Viridia"] = new Dictionary<string, object?>(),
    ["Ep1:Solo:Normal:Greennill"] = new Dictionary<string, object?>(),
    ["Ep2:Normal:Normal:Viridia"] = new Dictionary<string, object?>()
};
using (var input = JsonDocument.Parse(JsonSerializer.Serialize(rows))) catalog.ReadTables(input.RootElement);
var A = TechniqueSourceState.Available;
var U = TechniqueSourceState.Unavailable;
var Q = TechniqueSourceState.Unknown;
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 0, A, 1, 1);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 1, A, 3, 5);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 2, U);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 3, U);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 4, Q);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 5, A, 30, 30);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 6, Q);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 7, U);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", 8, Q);
CheckCell(catalog, 16, 1, "Normal", "Normal", "Viridia", 0, A, 1, 7);
CheckCell(catalog, 16, 1, "Normal", "Normal", "Viridia", 1, Q);
CheckCell(catalog, 14, 1, "Normal", "Normal", "Viridia", 0, A, 1, 1);
CheckCell(catalog, 14, 1, "Normal", "Normal", "Viridia", 1, Q);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Greennill", 0, A, 3, 3);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Skyly", 0, A, 3, 3);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Bluefull", 0, Q);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Purplenum", 0, Q);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Pinkal", 0, Q);
CheckCell(catalog, 0, 1, "Normal", "Hard", "Viridia", 1, A, 3, 5);
CheckCell(catalog, 0, 1, "Solo", "Normal", "Viridia", 1, A, 3, 5);
CheckCell(catalog, 0, 1, "Solo", "Normal", "Greennill", 1, A, 3, 5);
CheckCell(catalog, 0, 2, "Normal", "Normal", "Viridia", 0, Q);
CheckCell(catalog, 19, 1, "Normal", "Normal", "Viridia", 1, Q);
CheckCell(catalog, 0, 1, "Normal", "Normal", "Viridia", -1, Q);
var target = catalog.Source(0, 1, "Normal", "Normal", "Viridia", 1);
Check(target.Contains(3) && target.Contains(5) && !target.Contains(2) && !target.Contains(6), "inclusive target");
bool Close(double? actual, double expected) => actual.HasValue && Math.Abs(actual.Value - expected) < 1e-12;
Check(Close(catalog.DiskChance(0, 1, "Normal", "Normal", "Viridia", 0), 1.0 / 19), "weight normalization");
Check(Close(catalog.DiskChance(0, 1, "Normal", "Normal", "Viridia", 1, 4), 1.0 / 57), "uniform inclusive range");
Check(Close(catalog.DiskChance(0, 1, "Normal", "Normal", "Viridia", 1, 6), 0), "out-of-range target 0");
Check(Close(catalog.DiskChance(0, 1, "Normal", "Normal", "Viridia", 7), 0), "zero weight");
Check(Close(catalog.DiskChance(0, 1, "Normal", "Normal", "Viridia", 2), 0), "invalid range yields no disk");
Check(catalog.DiskChance(1, 1, "Normal", "Normal", "Viridia", 8) == null, "unknown other weight prevents denominator");
Check(catalog.DiskChance(0, 1, "Normal", "Normal", "Viridia", 4) == null, "malformed range");
Check(catalog.CommonSource(0, 1, "Normal", "Normal", 0).State == Q, "different and missing section tables are not universal");
Check(catalog.CommonDiskChance(0, 1, "Normal", "Normal", 0) == null, "different section probabilities unknown");
var shared = GameConstants.Sections.ToDictionary(section => "Ep1:Normal:Normal:" + section,
    section => (object)new { TechniqueIndexProbTable = Matrix(1), TechniqueLevelRanges = Matrix(0) });
using (var doc = JsonDocument.Parse(JsonSerializer.Serialize(shared))) catalog.ReadTables(doc.RootElement);
Check(catalog.CommonSource(0, 1, "Normal", "Normal", 0).State == A, "all identical section sources are shared");
Check(Close(catalog.CommonDiskChance(0, 1, "Normal", "Normal", 0), 1.0 / 19), "all identical section chances are shared");
var different = Matrix(1);
different[0][0] = 2;
shared["Ep1:Normal:Normal:Pinkal"] = new { TechniqueIndexProbTable = different, TechniqueLevelRanges = Matrix(0) };
using (var doc = JsonDocument.Parse(JsonSerializer.Serialize(shared))) catalog.ReadTables(doc.RootElement);
Check(catalog.CommonSource(0, 1, "Normal", "Normal", 0).State == A, "same ranges still shared");
Check(catalog.CommonDiskChance(0, 1, "Normal", "Normal", 0) == null, "different weights do not produce a universal chance");
var emptyWeights = Matrix(0);
using (var doc = JsonDocument.Parse(JsonSerializer.Serialize(new Dictionary<string, object> {
    ["Ep1:Normal:Normal:Viridia"] = new { TechniqueIndexProbTable = emptyWeights, TechniqueLevelRanges = Matrix(0) }
}))) catalog.ReadTables(doc.RootElement);
Check(catalog.DiskChance(0, 1, "Normal", "Normal", "Viridia", 0) == null, "zero total does not divide by zero");
Console.WriteLine($"Synthetic technique checks passed: {checks}");

// Optional full-data regression: use the directory already installed by the user.
// Expected counts and witnesses were calculated independently from the v0.3.0-beta ZIP.
if (args.Length != 1) return;
catalog = TechniqueCatalog.Load(args[0]);
var before = checks;
foreach (var technique in TechniqueCatalog.Definitions)
foreach (var name in GameConstants.Classes)
    Check(catalog.MaxLevel(technique.Id, name) is int cap && cap >= 0 && cap <= technique.MaxDiskLevel,
        $"dataset class cap {technique.Name}/{name}");
Check(catalog.MaxLevel(13, "HUmar") == 0 && catalog.MaxLevel(13, "RAmar") == 15, "Shifta restrictions");
Check(catalog.MaxLevel(11, "HUmar") == 15 && catalog.MaxLevel(11, "RAmar") == 0, "Jellen restrictions");
Check(catalog.MaxLevel(17, "FOmar") == 1 && catalog.MaxLevel(17, "RAmarl") == 0, "Reverser restrictions");
int available = 0, unavailable = 0, unknown = 0;
foreach (int ep in new[] {1, 2})
foreach (string mode in TechniqueCatalog.Modes)
foreach (string diff in TechniqueCatalog.Difficulties)
foreach (string section in GameConstants.Sections)
foreach (var technique in TechniqueCatalog.Definitions)
for (int area = 0; area < 10; area++)
{
    var cell = catalog.Source(technique.Id, ep, mode, diff, section, area);
    switch (cell.State)
    {
        case TechniqueSourceState.Available:
            available++;
            Check(cell.Minimum >= 1 && cell.Maximum >= cell.Minimum && cell.Maximum <= technique.MaxDiskLevel,
                $"dataset range {ep}/{mode}/{diff}/{section}/{technique.Name}/{area}");
            break;
        case TechniqueSourceState.Unavailable: unavailable++; break;
        default: unknown++; break;
    }
}
Check(available == 26180 && unavailable == 4220 && unknown == 0,
    $"dataset coverage: {available}/{unavailable}/{unknown}; expected 26180/4220/0");
CheckCell(catalog, 0, 1, "Solo", "Normal", "Viridia", 0, A, 1, 1);
CheckCell(catalog, 0, 1, "Solo", "Normal", "Viridia", 2, A, 1, 2);
CheckCell(catalog, 9, 1, "Solo", "Normal", "Viridia", 0, U);
CheckCell(catalog, 0, 1, "Normal", "Ultimate", "Viridia", 8, A, 21, 30);
CheckCell(catalog, 0, 2, "Solo", "Ultimate", "Pinkal", 0, A, 21, 30);
CheckCell(catalog, 16, 2, "Solo", "Ultimate", "Pinkal", 9, A, 4, 7);
// Verify every displayed source and every probability against all ten IDs,
 // and verify that the distribution of valid disks in each column sums to one.
foreach (int ep in new[] {1, 2})
foreach (string mode in TechniqueCatalog.Modes)
foreach (string diff in TechniqueCatalog.Difficulties)
for (int area = 0; area < 10; area++)
{
    double sum = 0;
    foreach (var t in TechniqueCatalog.Definitions)
    {
        var baseline = catalog.Source(t.Id, ep, mode, diff, "Viridia", area);
        var chance = catalog.DiskChance(t.Id, ep, mode, diff, "Viridia", area);
        Check(catalog.CommonSource(t.Id, ep, mode, diff, area) == baseline, "shared source");
        Check(chance is double probability && probability >= 0 && probability <= 1, "known probability");
        Check(catalog.CommonDiskChance(t.Id, ep, mode, diff, area) == chance, "shared chance");
        foreach (string section in GameConstants.Sections)
        {
            Check(catalog.Source(t.Id, ep, mode, diff, section, area) == baseline, "equal section range");
            Check(catalog.DiskChance(t.Id, ep, mode, diff, section, area) == chance, "equal section probability");
        }
        sum += chance.GetValueOrDefault();
        if (baseline.State == A)
        {
            double levelSum = 0;
            for (int level = baseline.Minimum; level <= baseline.Maximum; level++)
                levelSum += catalog.CommonDiskChance(t.Id, ep, mode, diff, area, level) ?? double.NaN;
            Check(Close(levelSum, chance.GetValueOrDefault()), "sum of individual level chances");
            Check(Close(catalog.CommonDiskChance(t.Id, ep, mode, diff, area, baseline.Maximum + 1), 0), "level above range");
        }
        else Check(Close(chance, 0), "unavailable disk zero probability");
    }
    Check(Close(sum, 1), "sum of disk probabilities");
}
Check(Close(catalog.CommonDiskChance(0, 1, "Solo", "Normal", 0), 0.25), "Foie forest 1 normal");
Check(Close(catalog.CommonDiskChance(0, 1, "Solo", "Ultimate", 6), 35.0 / 744), "Foie Mine 2 ultimate nonstandard total");
Check(Close(catalog.CommonDiskChance(0, 1, "Solo", "Ultimate", 6, 29), 35.0 / 744 / 11), "Foie Mine 2 level 29");
Check(Close(catalog.CommonDiskChance(0, 1, "Solo", "Ultimate", 8, 30), 0.0001), "Foie Ruins 2 level 30");
Console.WriteLine($"Full dataset checks passed: {checks - before}; available {available}, unavailable {unavailable}, unknown {unknown}");
