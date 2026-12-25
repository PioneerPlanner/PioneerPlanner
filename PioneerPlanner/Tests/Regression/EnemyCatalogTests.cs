using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void EnemyCatalogTests(string data)
    {
        var path = Path.Combine(data, "enemies.json");
        var catalog = EnemyCatalog.Load(path);
        Run("Enemies: canonical identities, context filtering and Ultimate aliases", () =>
        {
            Check(catalog.Definitions.Count == 100, "Enemy definition count changed");
            Check(catalog.Definitions.Select(e => e.Id).Distinct().Count() == 100, "Duplicate identity");
            Check(catalog.Browse(1,"Normal",null).Count == 61 && catalog.Browse(2,"Normal",null).Count == 62, "Episode counts changed");
            var booma = catalog.Browse(1,"Ultimate"," bartle ").Single();
            Check(booma.Id == "BOOMA" && booma.DisplayName("Normal") == "Booma" && booma.DisplayName("Ultimate") == "Bartle", "Ultimate alias lost");
            Check(catalog.Browse(2,"Normal","Booma").Count == 0, "Episode scope leaked");
            Check(catalog.Browse(1,"Normal","Hildetorr").Single().Id == "HILDEBLUE", "Alias search failed");
            Check(catalog.Browse(1,"Normal","no_such_enemy").Count == 0, "Empty search failed");
            Check(Loc.T("Enemies.Title",true) == "Encyclopédie des monstres" && Loc.T("Enemies.Title",false) == "Monster encyclopedia", "Missing bilingual title");
        });
        Run("Enemies: zone navigation order, complete coverage and stable aliases", () =>
        {
            var expected = new[]
            {
                ("Forest", "BOOMA GOBOOMA GIGOBOOMA RAG_RAPPY AL_RAPPY MONEST MOTHMANT SAVAGE_WOLF BARBAROUS_WOLF HILDEBEAR HILDEBLUE DRAGON"),
                ("Caves", "EVIL_SHARK PAL_SHARK GUIL_SHARK POISON_LILY NAR_LILY GRASS_ASSASSIN NANO_DRAGON POFUILLY_SLIME POUILLY_SLIME PAN_ARMS MIGIUM HIDOOM DE_ROL_LE"),
                ("Mines", "GILLCHIC DUBCHIC CANADINE CANADINE_GROUP CANANE SINOW_BEAT SINOW_GOLD GARANZ VOL_OPT_1 VOL_OPT_2"),
                ("Ruins", "DIMENIAN LA_DIMENIAN SO_DIMENIAN DELSABER CLAW BULCLAW BULK DARK_BELRA DARK_GUNNER DEATH_GUNNER CHAOS_SORCERER CHAOS_BRINGER DARK_FALZ_1 DARK_FALZ_2 DARK_FALZ_3"),
            };
            foreach (var difficulty in EnemyCatalog.Difficulties)
            {
                var rows = catalog.Browse(1, difficulty, null);
                Check(rows.Count == 61 && rows.Select(x => x.Id).Distinct().Count() == 61, "Episode I coverage changed");
                foreach (var (zone, ids) in expected)
                    Check(rows.Where(x => catalog.ZoneFor(x,1) == zone).Select(x => x.Id).SequenceEqual(ids.Split(' ')), "Zone order changed: " + zone);
                Check(rows.Select(x => catalog.ZoneFor(x,1)).Distinct().SequenceEqual(new[] { "Forest", "Caves", "Mines", "Ruins", "Other" }), "Zone grouping changed");
                var ep2 = catalog.Browse(2,difficulty,null);
                Check(ep2.Count == 62 && ep2.Select(x => x.Id).Distinct().Count() == 62, "Episode II coverage changed");
                Check(ep2.Select(x => catalog.ZoneFor(x,2)).Distinct().SequenceEqual(new[] { "Temple", "Spaceship", "CentralControl", "Seabed", "Tower", "Other" }), "Episode II groups changed");
            }
            var rare = catalog.Browse(1,"Ultimate","Pal Rappy").Single();
            Check(rare.Id == "AL_RAPPY" && catalog.ZoneFor(rare,1) == "Forest", "Rare alias changed zone");
            Check(catalog.ZoneFor(catalog.Definitions.Single(e => e.Id == "HILDEBEAR"),2) == "Temple", "Shared enemy zone leaked across episodes");
            foreach (var zone in new[] { "Forest", "Caves", "Mines", "Ruins", "Temple", "Spaceship", "CentralControl", "Seabed", "Tower", "Other" })
                foreach (var fr in new[] {true,false})
                    Check(Loc.T("Enemies.Zone." + zone,fr) != "Enemies.Zone." + zone, "Missing zone translation: " + zone);
        });
        Run("Enemies: exact stats and resistance indexes across all contexts, missing values preserved", () =>
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var tables = doc.RootElement.GetProperty("tables");
            int contexts = 0;
            foreach (var raw in doc.RootElement.GetProperty("enemyDefinitions").EnumerateArray())
            {
                var e = catalog.Definitions.Single(x => x.Id == raw.GetProperty("id").GetString());
                foreach (var ep in raw.GetProperty("episodes").EnumerateArray().Select(v => v.GetInt32()))
                foreach (var mode in EnemyCatalog.Modes)
                foreach (var diff in EnemyCatalog.Difficulties)
                {
                    var rows = tables.GetProperty($"Ep{ep}:{mode}").GetProperty(diff).EnumerateArray().ToDictionary(x => x.GetProperty("index").GetInt32());
                    foreach (var resist in new[] {false,true})
                    {
                        var index = raw.GetProperty(resist ? "resistIndexes" : "statsIndexes");
                        foreach (var field in resist ? EnemyCatalog.ResistKeys : EnemyCatalog.StatKeys)
                        {
                            int? expected = null;
                            if (index.GetArrayLength() == 1 && rows.TryGetValue(index[0].GetInt32(), out var row) && row.GetProperty(resist ? "resist" : "stats").TryGetProperty(field, out var value))
                                expected = value.GetInt32();
                            Check(catalog.Value(e,ep,mode,diff,field,resist) == expected, $"Parameter mismatch {e.Id}/{ep}/{mode}/{diff}/{field}");
                        }
                    }
                    contexts++;
                }
            }
            Check(contexts == 1000, "Unexpected number of enemy contexts");
            var booma = catalog.Definitions.Single(e => e.Id == "BOOMA");
            Check(catalog.Value(booma,1,"Offline","Normal","HP") == 60 && catalog.Value(booma,1,"Online","Normal","HP") == 92, "Mode stats mixed");
            Check(catalog.Value(booma,1,"Offline","Normal","ETH",true) == 15, "Resistance index mixed with stats index");
            Check(catalog.Value(booma,1,"Offline","Normal","DFP") == 0, "Zero became unknown");
            Check(catalog.Value(booma,2,"Offline","Normal","HP") == null && catalog.Value(booma,1,"Unknown","Normal","HP") == null, "Missing context fabricated");
            var missing = catalog.Definitions.Single(e => e.Id == "DUBWITCH");
            Check(catalog.Value(missing,1,"Offline","Normal","HP") == null, "Missing mapping fabricated");
        });
    }
}
