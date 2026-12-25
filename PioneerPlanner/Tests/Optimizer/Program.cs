using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

string data = args.Length == 0 ? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../Data")) : Path.GetFullPath(args[0]);
using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items_catalog.json")));
using var characters = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
var classes = characters.RootElement.GetProperty("classes");
var units = OptimizerUnits.Load(catalog.RootElement.GetProperty("items"), "en");
string[] keys = ["ATP", "DFP", "MST", "ATA", "EVP", "LCK"];
if (classes.GetArrayLength() != 12) throw new Exception("Class count");
AllLevels();
AuditCases();
SmallBudgets();
Console.WriteLine("Comparing material, MAG and Unit choices with exhaustive reference searches...");
Matrix(false);
Console.WriteLine("Checking 576 further Unit configurations...");
Matrix(true);
Console.WriteLine("Optimizer checks passed.");

static void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
}

void SmallBudgets()
{
    var hu = classes.EnumerateArray().Single(x => x.GetProperty("class").GetString() == "HUmar");
    var huraw = hu.GetProperty("levels")[199].GetProperty("statsDisplay");
    var hucap = hu.GetProperty("maxStatsDisplay");
    foreach (int luck in new[] { 99, 100, 101, 102 })
    {
        var input = MaterialInference.Keys.Select(k => k == "LCK" ? luck : huraw.GetProperty(k).GetInt32()).ToArray();
        bool ok = MaterialInference.TryInfer("HUmar", 200, huraw, hucap, input, out var output, out var err, out var ix);
        Check(luck % 2 == 0 ? ok && output[4] == (luck - 10) / 2 : !ok && err == "L097" && ix == 4, $"LCK import {luck}");
    }

    int exactTests = 0, exactMismatch = 0, allocation = 0, invalidAllocation = 0;
    foreach (var cls in classes.EnumerateArray())
    {
        string name = cls.GetProperty("class").GetString()!;
        bool cast = new[] { "HUcast", "HUcaseal", "RAcast", "RAcaseal" }.Contains(name);
        int limit = new[] { "HUmar", "RAmar", "RAmarl", "FOmar", "FOmarl" }.Contains(name) ? 250 : 150;
        foreach (int level in new[] { 1, 73, 125, 200 })
            foreach (int budget in new[] { 0, 2, 5 })
                foreach (int variant in new[] { 0, 1, 2 })
                {
                    var mag = variant == 0 ? new OptimizerMag(5, 0, 0, 0) : variant == 1 ? new OptimizerMag(5, 150, 45, 0) : new OptimizerMag(20, 25, 55, 100);
                    int[] bonusMag = { mag.Pow * 4, mag.Def * 2, cast ? 0 : mag.Mind * 4, mag.Dex, 0, 0 };
                    string?[] slots = variant == 0 ? new string?[] { "", "", "", "" } : variant == 1 ? new string?[] { "010320", "010320", "010341", "" } : new string?[] { "01031F", "01031B", "01030B", "01031D" };
                    int[] bonusUnits = variant == 0 ? new[] { 0, 0, 0, 0, 0, 0 } : variant == 1 ? new[] { 80, 80, cast ? 0 : 80, 8, 80, 80 } : new[] { 20, 120, cast ? 0 : 20, 32, 20, 80 };
                    string[] priorities = variant == 0 ? Array.Empty<string>() : variant == 1 ? new[] { "ATA", "MST" } : new[] { "DFP", "EVP", "ATP" };
                    int[] p = keys.Select((k, i) => (k, i)).Where(x => priorities.Contains(x.k)).Select(x => x.i).ToArray();
                    var prof = new OptimizerProfile(null, "audit", name, "Viridia", 1, limit - budget, 0, 0, 0, 0, 0, 0, mag.Def, mag.Pow, mag.Dex, mag.Mind, Array.Empty<string>());
                    var c = new OptimizerConstraints(new OptimizerRequest(prof, level), OptimizerMode.Custom, new(), true, slots);
                    var b = OptimizerSearch.Solve(c, classes, units, priorities);
                    var nat = cls.GetProperty("levels")[level - 1].GetProperty("statsDisplay");
                    var caps = cls.GetProperty("maxStatsDisplay");
                    var cap = keys.Select(k => caps.GetProperty(k).GetInt32() * 2).ToArray();
                    var active = Enumerable.Range(0, 6).Where(i => cap[i] > 0).ToArray();
                    p = p.Intersect(active).ToArray();
                    var start = keys.Select((k, i) => nat.GetProperty(k).GetInt32() * 2 + (i == 0 ? (limit - budget) * 4 : 0) + bonusMag[i] + bonusUnits[i]).ToArray();
                    (int, double, int, double, int, int) Score(int[] m)
                    {
                        var raw = start.Select((v, i) => v + 4 * m[i]).ToArray();
                        return (p.Count(i => raw[i] >= cap[i]), Math.Round(p.Sum(i => Math.Min(raw[i], cap[i]) / (double)cap[i]), 10),
                        active.Count(i => raw[i] >= cap[i]), Math.Round(active.Sum(i => Math.Min(raw[i], cap[i]) / (double)cap[i]), 10),
                        -active.Sum(i => Math.Max(0, raw[i] - cap[i])), -m.Sum());
                    }
                    var a = b.Additional;
                    Check(new[] { a.Power, a.Defense, a.Mind, a.Evade, a.Luck }.Min() >= 0 && (!cast || a.Mind == 0) && a.Power + a.Defense + a.Mind + a.Evade + a.Luck <= budget && b.Mag == mag && b.UnitSlots.SequenceEqual(slots), name + " invalid allocation");
                    var observed = Score(new[] { a.Power, a.Defense, a.Mind, 0, a.Evade, a.Luck });
                    var best = Score(new int[6]);
                    for (int atp = 0; atp <= budget; atp++)
                        for (int dfp = 0; dfp <= budget - atp; dfp++)
                            for (int mst = 0; mst <= (cast ? 0 : budget - atp - dfp); mst++)
                                for (int evp = 0; evp <= budget - atp - dfp - mst; evp++)
                                    for (int lck = 0; lck <= budget - atp - dfp - mst - evp; lck++)
                                    {
                                        var score = Score(new[] { atp, dfp, mst, 0, evp, lck });
                                        if (score.CompareTo(best) > 0) best = score;
                                    }
                    exactTests++;
                    if (best != observed) { exactMismatch++; Console.WriteLine(JsonSerializer.Serialize(new { kind = "mismatch", name, level, budget, variant, observed, best })); }
                }
        foreach (int level in new[] { 1, 100, 200 })
        {
            var prof = new OptimizerProfile(null, "audit", name, "Viridia", 1, 0, 0, 0, 0, 0, 7, cast ? 0 : 11, 0, 0, 0, 0, Array.Empty<string>());
            var c = new OptimizerConstraints(new OptimizerRequest(prof, level), OptimizerMode.Standard, new(), false, OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
            var b = OptimizerSearch.Solve(c, classes, units);
            allocation++;
            if (!OptimizerMaterials.TryBudget(prof, b.Additional, out var mb) || mb == null || mb.HpRemaining != 0 || mb.TpRemaining != 0 || b.Mag.Def < 5 || OptimizerMags.Level(b.Mag) != 200 || (cast && (b.Mag.Mind != 0 || b.Additional.Mind != 0))) invalidAllocation++;
        }
    }
    Console.WriteLine(JsonSerializer.Serialize(new { kind = "counts", exactTests, exactMismatch, allocation, invalidAllocation }));
    Check(exactTests == 432 && exactMismatch == 0 && allocation == 36 && invalidAllocation == 0, "Material allocation or Standard failure");
}

void Matrix(bool expanded)
{
    var direct = new[] { 0, 2, 3, 4, -1, -1, 1, 5 };
    var kinds = new string?[][] { new string?[] { "", "", "", "" }, new string?[] { "010320", "010320", "010341", "" }, new string?[] { "01030B", "01031B", "010303", "01031D" } };
    void Emit(object a) => Console.WriteLine(JsonSerializer.Serialize(a));
    var counts = new Dictionary<string, int>();
    void Count(string label) => counts[label] = counts.GetValueOrDefault(label) + 1;
    void Verify(string area, string test, bool result)
    {
        Count(area + (result ? ":pass" : ":fail"));
        if (!result) Emit(new { area, test, result });
    }
    bool Throws(Action action)
    {
        try { action(); return false; } catch (ArgumentException) { return true; }
    }
    (bool, bool) Flags(string n) => (new[] { "HUcast", "HUcaseal", "RAcast", "RAcaseal" }.Contains(n), new[] { "HUmar", "RAmar", "RAmarl", "FOmar", "FOmarl" }.Contains(n));
    int[] RawBonus(OptimizerUnit item)
    {
        int[] r = new int[6];
        if (item.Stat == 8)
        {
            for (int j = 0; j < 6; j++) r[j] = j == 3 ? (int)(item.Amount * 0.2) : item.Amount * 2;
        }
        else if (item.Stat >= 0 && item.Stat < 8 && direct[item.Stat] >= 0) r[direct[item.Stat]] = item.Amount * 2;
        return r;
    }
    var opts = units.Values.Where(u => u.Stat >= 0 && u.Stat <= 8 && u.Stat != 4 && u.Stat != 5 && u.Amount > 0)
     .GroupBy(u => (u.Stat, u.Amount)).Select(g => g.OrderBy(x => x.Id).First()).OrderBy(x => x.Id).ToArray();
    var options = opts.Select(u => (u.Id, a: RawBonus(u))).Prepend(("", new int[6])).ToArray();
    var seed = new Random(42424);
    foreach (var cls in classes.EnumerateArray())
    {
        var name = cls.GetProperty("class").GetString()!;
        var (bot, human) = Flags(name); var limit = human ? 250 : 150; var tp = bot ? 0 : 125;
        var p = new OptimizerProfile(null, "audit", name, "Viridia", 1, 0, 0, 0, 0, 0, 0, 0, 5, 0, 0, 0, Array.Empty<string>());
        var c = new OptimizerConstraints(new(p, 1), OptimizerMode.Custom, new(), true, kinds[0]);
        if (!expanded)
        {
            var full = new MaterialAllocation(limit, 0, 0, 0, 0, 125, tp);
            var chk = new (string, MaterialAllocation, bool)[]
            {
                ("zero",new(),true),
                ("limit",full,true),
                ("common_over",full with{Power=limit+1},false),
                ("common_split_over",full with{Luck=1},false),
                ("negative",new(Power:-1),false),
                ("hp_over",full with{HP=126},false),
                ("tp_over",full with{TP=tp+1},false),
                ("mind",new(Mind:1),!bot),
                ("tp",new(TP:1),!bot),
                ("overflow",new(Power:int.MaxValue,Defense:int.MaxValue),false),
            };
            foreach (var (label, a, ok) in chk) Verify("materials", name + ":" + label, OptimizerMaterials.TryBudget(p, a, out _) == ok);
            Verify("materials", name + ":consumed-plus-planned", !OptimizerMaterials.TryBudget(p with { PowerMaterials = limit }, new(Power: 1), out _));
            foreach (var (label, m, ok) in new (string, OptimizerMag, bool)[]
            {
                ("fresh",new(5,0,0,0),true),
                ("max",new(5,195,0,0),true),
                ("all_def",new(200,0,0,0),true),
                ("android_saved_mind",new(5,0,0,195),true),
                ("below_def",new(4,0,0,0),false),
                ("negative",new(5,-1,0,0),false),
                ("overlevel",new(5,196,0,0),false),
                ("overflow",new(int.MaxValue,int.MaxValue,0,0),false)
            })
            {
                Verify("mag", name + ":" + label, OptimizerMags.IsValid(m) == ok);
            }
            Verify("mag", name + ":lock_conflict", Throws(() => OptimizerMags.Resolve(c, new(5, 1, 0, 0))));
            Verify("mag", name + ":required_and_locked", Throws(() => OptimizerSearch.Solve(c with { RequiredMagForm = 63 }, classes, units)));
            Verify("units", name + ":too_few", Throws(() => OptimizerUnits.Project(c with { UnitSlots = new string?[3] }, classes, units)));
            Verify("units", name + ":too_many", Throws(() => OptimizerUnits.Project(c with { UnitSlots = new string?[5] }, classes, units)));
            Verify("units", name + ":missing", Throws(() => OptimizerUnits.Project(c with { UnitSlots = new string?[] { "bogus", "", "", "" } }, classes, units)));
            foreach (var (label, us) in new (string, string?[])[]
            {
                ("all_free",new string?[]{"","","",""}),
                ("all_locked_same",new string?[]{"010320","010320","010320","010320"}),
                ("all_auto",new string?[4]),
                ("mixed",new string?[]{null,"010341",null,""})
            })
            {
                var cc = c with { UnitSlots = us }; var b = OptimizerSearch.Solve(cc, classes, units);
                Verify("units", name + ":" + label, us.Select((v, i) => v == null || v == b.UnitSlots[i]).All(x => x) && b.UnitSlots.Count == 4 && b.UnitSlots.All(v => v != null && (v == "" || units.ContainsKey(v))));
            }

        }
        if (!expanded) Joint();
        // Independent joint search, two automatic slots, three materials left.
        void Joint()
        {
            var jp = p with { PowerMaterials = limit - 83, DefenseMaterials = 40, EvadeMaterials = 30, LuckMaterials = 10, MagDef = 5, MagPow = 120, MagDex = 51, MagMind = 24 };
            string?[] fixedSlots = [null, "010320", null, ""];
            var b = OptimizerSearch.Solve(c with { Request = new(jp, 200), UnitSlots = fixedSlots }, classes, units, ["DFP", "ATA"]);
            var mat = b.Additional;
            var stats = cls.GetProperty("levels")[199].GetProperty("statsDisplay");
            var caps = keys.Select(k => 2 * cls.GetProperty("maxStatsDisplay").GetProperty(k).GetInt32()).ToArray();
            int[] initial = [4 * (limit - 83 + 120), 4 * 40 + 10, bot ? 0 : 96, 51, 120, 40];
            for (int i = 0; i < 6; i++) initial[i] += stats.GetProperty(keys[i]).GetInt32() * 2 + RawBonus(units["010320"])[i];
            (int, double, int, double, int, int, int) Rank(int[] x, int[] y, int[] m, int occupied)
            {
                int pc = 0, n = 0, w = 0; double ps = 0, s = 0;
                for (int i = 0; i < 6; i++)
                {
                    if (caps[i] == 0) continue;
                    int r = initial[i] + x[i] + y[i] + 4 * m[i];
                    double fraction = Math.Min(1, r / (double)caps[i]);
                    n += r >= caps[i] ? 1 : 0; s += fraction; w += Math.Max(0, r - caps[i]);
                    if (i == 1 || i == 3) { pc += r >= caps[i] ? 1 : 0; ps += fraction; }
                }
                return (pc, Math.Round(ps, 10), n, Math.Round(s, 10), -w, -m.Sum(), -occupied);
            }
            int[] Bonus(string? id) => id == "" ? new int[6] : RawBonus(units[id!]);
            int[] actual = [mat.Power, mat.Defense, mat.Mind, 0, mat.Evade, mat.Luck];
            Check(b.UnitSlots[1] == "010320" && b.UnitSlots[3] == "" && b.Mag == new OptimizerMag(5, 120, 51, 24) && actual.Min() >= 0 && actual.Sum() <= 3 && (!bot || mat.Mind == 0), name + " joint legality");
            var score = Rank(Bonus(b.UnitSlots[0]), Bonus(b.UnitSlots[2]), actual, b.UnitSlots.Count(id => id != "") - 1);
            var zero = new int[6];
            var best = Rank(zero, zero, zero, 0);
            var choices = options.Where(o => !bot || o.Item1 == "" || units[o.Item1].Stat != 1).ToArray();
            int[] alloc = new int[6];
            void Distribute(int i, int left)
            {
                if (i == 6)
                {
                    for (int a = 0; a < choices.Length; a++) for (int d = a; d < choices.Length; d++)
                        {
                            var rank = Rank(choices[a].Item2, choices[d].Item2, alloc, (a > 0 ? 1 : 0) + (d > 0 ? 1 : 0));
                            if (rank.CompareTo(best) > 0) best = rank;
                        }
                    return;
                }
                for (int j = 0; j <= ((i == 3 || bot && i == 2) ? 0 : left); j++) { alloc[i] = j; Distribute(i + 1, left - j); }
            }
            Distribute(0, 3);
            Verify("joint", name, best == score);
        }

        var levels = expanded ? new[] { 100, 150, 175, 200 } : new[] { 1, 73, 125, 200 };
        foreach (int level in levels) foreach (int repetition in Enumerable.Range(0, expanded ? 12 : 3))
            {
                int variant = repetition % 3;
                int[] m = new int[6]; int available = limit;
                int[] matMap = bot ? new[] { 0, 1, 4, 5 } : new[] { 0, 1, 2, 4, 5 };
                if (expanded)
                {
                    var cuts = new[] { 0, limit }.Concat(Enumerable.Range(0, matMap.Length - 1).Select(_ => seed.Next(limit + 1))).Order().ToArray();
                    foreach (var (i, j) in matMap.Select((i, j) => (i, j))) m[i] = cuts[j + 1] - cuts[j];
                }
                else
                {
                    foreach (var i in matMap.SkipLast(1)) { m[i] = seed.Next(available + 1); available -= m[i]; }
                    m[matMap[^1]] = available;
                }
                int md = expanded ? seed.Next(5, 31) : 5, mp = expanded ? seed.Next(200 - md + 1) : 120;
                int mx = expanded ? (bot ? 200 - md - mp : seed.Next(201 - md - mp)) : 50;
                int mm = 200 - md - mp - mx;
                var prof = p with { PowerMaterials = m[0], DefenseMaterials = m[1], MindMaterials = m[2], EvadeMaterials = m[4], LuckMaterials = m[5], MagDef = md, MagPow = mp, MagDex = mx, MagMind = mm };
                var nat = cls.GetProperty("levels")[level - 1].GetProperty("statsDisplay");
                var max = cls.GetProperty("maxStatsDisplay");
                int[] cap = keys.Select(k => max.GetProperty(k).GetInt32() * 2).ToArray();
                int[] start = keys.Select((k, i) => nat.GetProperty(k).GetInt32() * 2 + 4 * m[i]).ToArray();
                string[] pri = variant == 0 ? Array.Empty<string>() : variant == 1 ? new[] { "ATA", "MST" } : new[] { "DFP", "EVP" };
                bool[] priority = keys.Select(k => pri.Contains(k)).ToArray();
                (int, double, int, double, int, int) Score(int[] raw, int n)
                {
                    int pc = 0, caps = 0, w = 0; double pcover = 0, cover = 0;
                    for (int i = 0; i < 6; i++) if (cap[i] > 0)
                        {
                            bool capped = raw[i] >= cap[i]; double ratio = Math.Min(raw[i], cap[i]) / (double)cap[i];
                            if (capped) caps++; cover += ratio; w += Math.Max(0, raw[i] - cap[i]);
                            if (priority[i]) { if (capped) pc++; pcover += ratio; }
                        }
                    return (pc, Math.Round(pcover, 10), caps, Math.Round(cover, 10), -w, -n);
                }
                void BonusMag(int[] raw, OptimizerMag mm) { raw[0] += 4 * mm.Pow; raw[1] += 2 * mm.Def; if (!bot) raw[2] += 4 * mm.Mind; raw[3] += mm.Dex; }
                void BonusUnits(int[] raw, IEnumerable<string?> slots)
                {
                    foreach (string? id in slots) if (!string.IsNullOrEmpty(id))
                        {
                            var bonus = RawBonus(units[id]);
                            for (int i = 0; i < 6; i++) if (!bot || i != 2) raw[i] += bonus[i];
                        }
                }
                (int, double, int, double, int, int) got = default, better = default;
                if (!expanded)
                {
                    var fixedSlots = kinds[variant]; var cf = c with { Request = new(prof, level), KeepMag = false, UnitSlots = fixedSlots };
                    var b = OptimizerSearch.Solve(cf, classes, units, pri);
                    Check(b.Mag.Def >= 5 && b.Mag.Pow >= 0 && b.Mag.Dex >= 0 && b.Mag.Mind >= 0 && (!bot || b.Mag.Mind == 0) && b.Mag.Def + b.Mag.Pow + b.Mag.Dex + b.Mag.Mind == 200 && b.UnitSlots.SequenceEqual(fixedSlots), name + " free MAG");
                    var rawFixed = (int[])start.Clone(); BonusUnits(rawFixed, fixedSlots);
                    var actual = (int[])rawFixed.Clone(); BonusMag(actual, b.Mag);
                    got = Score(actual, 0);
                    better = (-1, 0, 0, 0, 0, 0); OptimizerMag? bm = null;
                    var q = (int[])rawFixed.Clone();
                    for (int def = 5; def <= 200; def++) for (int pow = 0; pow <= 200 - def; pow++) for (int dex = 0; dex <= 200 - def - pow; dex++)
                            {
                                int mind = 200 - def - pow - dex;
                                if (bot && mind != 0) continue;
                                q[0] = rawFixed[0] + 4 * pow; q[1] = rawFixed[1] + 2 * def; q[2] = rawFixed[2] + 4 * mind; q[3] = rawFixed[3] + dex;
                                var score = Score(q, 0);
                                if (score.CompareTo(better) > 0) { better = score; bm = new(def, pow, dex, mind); }
                            }
                    Count(better == got ? "mag-exact:no-gap" : "mag-exact:gap");
                    if (better != got) Emit(new { area = "mag-exact", name, level, variant, prof, pri, fixedSlots, got = got.ToString(), better = better.ToString(), actualMag = b.Mag, exactMag = bm });

                }
                var slots = variant == 0 ? new string?[] { null, "010341", "", null } : variant == 1 ? new string?[4] : new string?[] { null, "010320", "010341", "" };
                var cu = c with { Request = new(prof, level), KeepMag = true, UnitSlots = slots };
                var ubuild = OptimizerSearch.Solve(cu, classes, units, pri);
                Check(ubuild.Mag == new OptimizerMag(md, mp, mx, mm) && ubuild.UnitSlots.Count == 4 && slots.Select((id, i) => ubuild.UnitSlots[i] != null && (id == null || id == ubuild.UnitSlots[i])).All(v => v), name + " fixed MAG or slots");
                Check(ubuild.Additional == new MaterialAllocation(HP: 125, TP: tp), name + " spent materials");
                var aa = (int[])start.Clone(); BonusMag(aa, ubuild.Mag); BonusUnits(aa, ubuild.UnitSlots);
                var isauto = slots.Select((v, i) => (v, i)).Where(x => x.v == null).Select(x => x.i).ToArray();
                got = Score(aa, isauto.Count(i => !string.IsNullOrEmpty(ubuild.UnitSlots[i])));
                var unf = (int[])start.Clone(); BonusMag(unf, ubuild.Mag); BonusUnits(unf, slots);
                better = (-1, 0, 0, 0, 0, 0); string?[]? bslots = null; var testSlots = (string?[])slots.Clone();
                void Enumerate(int d, int first, int count)
                {
                    if (d == isauto.Length)
                    {
                        var score = Score(unf, count);
                        if (score.CompareTo(better) > 0) { better = score; bslots = (string?[])testSlots.Clone(); }
                        return;
                    }
                    for (int i = first; i < options.Length; i++)
                    {
                        var (id, delta) = options[i];
                        if (bot && id != "" && units[id].Stat == 1) continue;
                        testSlots[isauto[d]] = id;
                        for (int k = 0; k < 6; k++) if (!bot || k != 2) unf[k] += delta[k];
                        Enumerate(d + 1, i, count + (i == 0 ? 0 : 1));
                        for (int k = 0; k < 6; k++) if (!bot || k != 2) unf[k] -= delta[k];
                    }
                }
                Enumerate(0, 0, 0);
                Count(better == got ? "units-exact:no-gap" : "units-exact:gap");
                if (better != got) Emit(new { area = "units-exact", name, level, variant, prof, pri, slots, got = got.ToString(), better = better.ToString(), testedSlots = ubuild.UnitSlots, exactSlots = bslots });
            }
    }
    Emit(new { counts });

    Check(counts.GetValueOrDefault("units-exact:no-gap") == (expanded ? 576 : 144), "Unit ranking");
    if (!expanded) Check(counts.GetValueOrDefault("materials:pass") == 132 && counts.GetValueOrDefault("mag:pass") == 120 && counts.GetValueOrDefault("units:pass") == 84 && counts.GetValueOrDefault("mag-exact:no-gap") == 144 && counts.GetValueOrDefault("joint:pass") == 12, "Reference mismatch");

}

void AllLevels()
{
    int profiles = 0;
    foreach (var cls in classes.EnumerateArray())
    {
        string name = cls.GetProperty("class").GetString()!;
        bool bot = name is "HUcast" or "HUcaseal" or "RAcast" or "RAcaseal";
        var profile = new OptimizerProfile(null, "projection", name, "Viridia", 1, 1, 2, bot ? 0 : 3, 4, 5, 6, bot ? 0 : 7, 5, 120, 51, 24, []);
        var planned = new MaterialAllocation(11, 12, bot ? 0 : 13, 14, 15, 16, bot ? 0 : 17);
        string?[] slots = ["01031E", "010320", "010313", "010317"];
        var caps = cls.GetProperty("maxStatsDisplay");
        for (int level = 1; level <= 200; level++)
        {
            var c = new OptimizerConstraints(new(profile, level), OptimizerMode.Custom, planned, true, slots);
            var rows = OptimizerUnits.Project(c, classes, units);
            var natural = cls.GetProperty("levels")[level - 1].GetProperty("statsDisplay");
            int N(string key) => natural.GetProperty(key).GetInt32();
            int C(string key) => caps.GetProperty(key).GetInt32();
            int mst = bot ? 0 : N("MST") + 2 * (3 + 13 + 24) + 25;
            int tp = bot ? 0 : (int)((Math.Min(mst, C("MST")) + level - 1) * (name.StartsWith("FO") ? 1.5 : 1)) + 2 * (7 + 17) + 80;
            double[] expected = [N("ATP")+2*(1+11+120)+25,N("DFP")+2*(2+12)+5+25,mst,
                N("ATA")+51/2.0+2.5,N("EVP")+2*(4+14)+25,N("LCK")+2*(5+15)+25,N("HP")+2*(6+16)+80,tp];
            string[] stats = [.. keys, "HP", "TP"];
            Check(rows.Count == 8, name + " projection rows");
            for (int i = 0; i < 8; i++)
            {
                string key = stats[i];
                var row = rows.Single(x => x.Stat == key);
                int? cap = i < 6 ? C(key) : null;
                double effective = Math.Min(expected[i], cap ?? int.MaxValue);
                Check(row.Natural == N(key) && row.Raw == expected[i] && row.Effective == effective && row.Cap == cap && row.Excess == expected[i] - effective,
                    $"{name} {level} {key} expected {expected[i]} got {row.Raw}");
            }
            profiles++;
        }
    }
    Console.WriteLine($"{profiles} profiles, {profiles * 8} projected stats checked.");
}

void AuditCases()
{
    var ra = new OptimizerProfile(null, "audit", "RAcaseal", "Viridia", 1, 49, 32, 0, 39, 30, 0, 0, 5, 120, 50, 25, []);
    var fo = new OptimizerProfile(null, "audit", "FOmarl", "Viridia", 1, 59, 101, 46, 6, 38, 0, 0, 21, 33, 25, 121, []);
    foreach (var (p, caps, excess, used) in new[] { (ra, 5, 60.0, 4), (fo, 6, 166.5, 4), (fo, 6, 169.5, 3) })
    {
        string?[] slots = new string?[4];
        if (used == 3) slots[3] = "";
        var input = new OptimizerConstraints(new(p, 200), OptimizerMode.Custom, new(), true, slots);
        var b = OptimizerSearch.Solve(input, classes, units, ["ATA", "MST"]);
        Check(b.Capped == caps && b.Rows.Sum(r => r.Excess) == excess && b.UnitSlots.Count(id => !string.IsNullOrEmpty(id)) == used
            && (used == 4 || b.UnitSlots[3] == ""), $"Audit case failed for {p.ClassName} with {used} slots");
        Console.WriteLine($"{p.ClassName} {b.Capped} caps, excess {excess}, {used} slots. {string.Join(", ", b.UnitSlots)}");
    }
}
