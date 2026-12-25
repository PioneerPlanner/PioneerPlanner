using PioneerPlanner.Services;
using System.Text.Json;

var folder = args.Length > 0 ? args[0] : Path.GetFullPath("Data");
using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "items_catalog.json")));
var items = document.RootElement.GetProperty("items").EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
JsonElement? Lookup(string id) => items.TryGetValue(id, out var item) ? item.GetProperty("parameters") : null;
var shop = ShopCatalog.Load(folder, Lookup);
int checks = 0, contexts = 0, total = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception("FAIL: " + description);
    checks++;
}
ShopOffer? Get(ShopKind kind, string id, int level, int difficulty = 0, int section = 0) =>
    shop.Query(kind, level, difficulty, section).SingleOrDefault(o => o.Id == id);
var weapon = ShopKind.Weapon;
var tool = ShopKind.Consumable;
var disk = ShopKind.Disk;
Check(GameConstants.Sections.Length == 10 && GameConstants.Sections[8] == "Yellowboze", "Section order");
Check(shop.Query(weapon, 1, 0, 0).Select(o => o.Id).Order().SequenceEqual(new[] { "000100","000300","000600","000700","000A00" }), "Initial weapons");
Check(Get(weapon, "000804", 150, 3, 8) == null && Get(weapon, "000804", 151, 3, 8)?.Grind == new ShopRange(0, 9), "Yellowboze Vulcan 151");
Check(Get(weapon, "000804", 151, 3, 4)?.Grind == new ShopRange(3, 9), "Purplenum favored grind cap");
Check(Get(weapon, "000904", 151, 3, 0) != null && Get(weapon, "000904", 151, 3, 9) == null, "Viridia and Whitill differ");
Check(Get(weapon, "000804", 151, 0, 8) == null, "Difficulty matters");
Check(shop.IrregularWeights(61, 1, 1) && !shop.IrregularWeights(60, 1, 1), "Hard Greennill weight warning");
Check(Get(ShopKind.Armor, "010116", 99, 3) == null && Get(ShopKind.Armor, "010116", 100, 3) != null, "Ultimate armor 100");
Check(Get(ShopKind.Armor, "010117", 150, 3) == null && Get(ShopKind.Armor, "010117", 151, 3) != null, "Ultimate armor 151");
Check(Get(ShopKind.Shield, "010214", 150, 3) == null && Get(ShopKind.Shield, "010214", 151, 3) != null, "Ultimate shields 151");
Check(Get(ShopKind.Armor, "010117", 200, 2) == null, "No Ultimate shift in Very Hard");
Check(shop.Query(ShopKind.Unit, 10, 0, 0).Count == 0 && shop.Query(ShopKind.Unit, 11, 0, 0).Count == 11, "First units");
Check(Get(tool, "030000", 44)?.Fixed == true && Get(tool, "030000", 45) == null, "Monomate 44/45");
Check(Get(tool, "030100", 44)?.Price == new ShopRange(100, 100) && Get(tool, "030100", 45) == null, "Monofluid");
Check(Get(tool, "030001", 10) == null && Get(tool, "030001", 11)?.Fixed == true, "Dimate starts at 11");
Check(Get(tool, "030A00", 10) == null && Get(tool, "030A00", 11)?.Fixed == false, "Monogrinder");
Check(Get(tool, "030500", 25) == null && Get(tool, "030500", 26)?.Price == new ShopRange(5000, 5000), "Star Atomizer");
Check(Get(tool, "030900", 200) == null, "Zero weight Scape Doll");
Check(Get(disk, "030200", 1)?.DiskLevels == new ShopRange(1,1) && Get(disk, "030200", 9)?.DiskLevels == new ShopRange(3,3), "Foie divisor");
Check(Get(disk, "03020D", 10)?.DiskLevels == new ShopRange(1,1), "Level-one table entry");
Check(Get(disk, "030202", 10) == null && Get(disk, "030202", 11) != null, "Rafoie table order");
Check(Get(disk, "03020E", 11)?.Price == new ShopRange(5000,5000), "Ryuker price");
Check(Get(disk, "030200", 26)?.DiskLevels == new ShopRange(3,10) && Get(disk, "030200", 43)?.DiskLevels == new ShopRange(4,12), "Foie ranges");
Check(Get(disk, "030200", 61)?.Price == new ShopRange(500,1400), "Foie price range");
Check(Get(disk, "030210", 200)?.DiskLevels == new ShopRange(2,2), "Anti divisor caps at player level 99");
foreach (int n in new[] { -1, 0, 201 })
{
    try { shop.Query(tool, n, 0, 0); throw new Exception("Invalid level accepted"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
Console.WriteLine($"Shop witnesses passed: {checks}");
var known = new HashSet<string>();
foreach (var kind in Enum.GetValues<ShopKind>())
for (int difficulty = 0; difficulty < 4; difficulty++)
for (int section = 0; section < 10; section++)
{
    var all = shop.Query(kind, 1, difficulty, section, true);
    Check(all.Select(o => o.Id).Distinct().Count() == all.Count, "Duplicate entry");
    foreach (var o in all)
    {
        known.Add(o.Id);
        Check(items.ContainsKey(o.Id) && !items[o.Id].GetProperty("placeholder_name").GetBoolean(), "Missing item " + o.Id);
        Check(o.Levels.All(r => r.Low >= 1 && r.Low <= r.High && r.High <= 200), "Invalid band");
    }
    for (int level = 1; level <= 200; level++)
    {
        contexts++;
        var offers = shop.Query(kind, level, difficulty, section);
        total += offers.Count;
        var ids = offers.Select(x => x.Id).ToHashSet();
        Check(ids.Count == offers.Count && ids.SetEquals(all.Where(o => o.Levels.Any(b => b.Includes(level))).Select(o => o.Id)), "Availability mismatch");
        if (kind != weapon && (section != 0 || difficulty != 0))
        {
            int effective = (kind is ShopKind.Armor or ShopKind.Shield) && difficulty == 3 ? 3 : 0;
            Check(ids.SetEquals(shop.Query(kind, level, effective, 0).Select(o => o.Id)), "Irrelevant filter changed stock");
        }
        foreach (var o in offers)
        {
            Check(o.Active && o.Kind == kind, "Invalid active flag");
            if (kind == weapon)
                Check(o.Grind is ShopRange g && g.Low >= 0 && g.High >= g.Low &&
                    g.High <= items[o.Id].GetProperty("parameters").GetProperty("MaxGrind").GetInt32(), "Weapon grind");
            if (kind == disk)
                Check(o.Id != "030209" && o.Id != "030212" && o.DiskLevels is ShopRange l &&
                    l.Low > 0 && l.High >= l.Low && l.High <= 15, "Invalid disk");
            if (kind == disk || kind == tool)
                Check(o.Price is ShopRange p && p.Low > 0 && p.High >= p.Low, "Invalid price");
        }
    }
}
Check(contexts == 48000 && total == 693530 && known.Count == 158, "Unexpected stock totals for the V23.2.1 tables");
Console.WriteLine($"Shop dataset: {contexts} contexts, {known.Count} item IDs, {total} active rows.");
var temporary = Directory.CreateTempSubdirectory("PioneerPlanner-shop-");
try
{
    var path = temporary.FullName;
    File.Copy(Path.Combine(folder, "shop_armor.json"), Path.Combine(path, "shop_armor.json"));
    File.WriteAllText(Path.Combine(path, "shop_tools.json"), "{");
    File.WriteAllText(Path.Combine(path, "shop_weapons_hard.json"), "{}");
    var broken = ShopCatalog.Load(path, Lookup);
    Check(!broken.HasData(tool,0,0) && !broken.HasData(disk,0,0) && !broken.HasData(weapon,1,1) &&
          !broken.HasData(weapon,3,1) && broken.HasData(ShopKind.Unit,0,0), "Missing or malformed data isolation");
    try { broken.Query(tool, 1,0,0); throw new Exception("Missing table looks empty"); }
    catch (InvalidDataException) { checks++; }
    var raw = File.ReadAllText(Path.Combine(folder, "shop_tools.json"));
    File.WriteAllText(Path.Combine(path, "shop_tools.json"), raw.Replace("\"PlayerLevelDivisor\": 3}", "\"PlayerLevelDivisor\": 0}"));
    Check(!ShopCatalog.Load(path,Lookup).HasData(disk,0,0), "Zero divisor rejection");
    File.WriteAllText(Path.Combine(path, "shop_tools.json"), raw);
    Check(ShopCatalog.Load(path, _ => null).Query(tool,1,0,0).All(o => o.Price == null), "No invented prices");
}
finally { temporary.Delete(true); }
Console.WriteLine($"PASS: {checks} checks.");
