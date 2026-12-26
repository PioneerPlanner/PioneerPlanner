using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

// Runs the actual application assembly, not a second implementation of its rules.
internal static partial class Program
{
    private static int failures;
    private static int passed;
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var data = args.Length == 0 ? Path.Combine(AppContext.BaseDirectory, "Data") : args[0];
        Console.WriteLine("PioneerPlanner — V1.0.1 regression tests");
        System.Windows.Application? app = null;
        try
        {
            // All WPF checks run on this STA with the real shared application theme.
            // Do not instantiate PioneerPlanner.App: its startup loads user preferences.
            app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary {
                Source = new Uri("/PioneerPlanner;component/Themes/PioneerTheme.xaml", UriKind.Relative)
            });
            Check(app.Resources["PioneerSearchClear"] is System.Windows.Style &&
                app.Resources["PioneerSearchField"] is System.Windows.Style, "Shared search styles missing");
            using var items = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items_catalog.json")));
            using var feeding = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "items.json")));
            var catalog = items.RootElement.GetProperty("items");
            var tables = feeding.RootElement.GetProperty("MagFeedResults");
            var recipes = MagRecipeService.Load(Path.Combine(data, "mag_recipes.json")).Recipes;
            Run("Character: roster filters, ordering and non-mutating views", () => {
                var z = new Character { Name="Zeta", ClassName="RAmar", SectionId="Yellowboze", Level=128, CreatedAt=new DateTime(2026,1,1) };
                var a = new Character { Name="Alpha", ClassName="FOmarl", SectionId="Whitill", Level=200, CreatedAt=new DateTime(2026,2,1) };
                var roster = new List<Character> { z, a };
                Check(CharacterRoster.Filter(roster,"  yellowBOZE ",null,0).Single()==z,"Section search failed");
                Check(CharacterRoster.Filter(roster,"ALPHA",null,0).Single()==a,"Name search failed");
                Check(CharacterRoster.Filter(roster,"ramar",null,0).Single()==z,"Class search failed");
                Check(CharacterRoster.Filter(roster,"", "FOmarl",0).Single()==a,"Class filter failed");
                Check(CharacterRoster.Filter(roster,"alpha", "RAmar",0).Count==0,"Combined filter failed");
                Check(CharacterRoster.Filter(roster,"",null,0).SequenceEqual(new[]{a,z}),"Name ordering failed");
                Check(CharacterRoster.Filter(roster,"",null,1).SequenceEqual(new[]{a,z}),"Descending level ordering failed");
                Check(CharacterRoster.Filter(roster,"",null,2).SequenceEqual(new[]{z,a}),"Ascending level ordering failed");
                Check(CharacterRoster.Filter(roster,"",null,3).SequenceEqual(new[]{a,z}),"Date ordering failed");
                Check(CharacterRoster.Filter(Array.Empty<Character>(),"",null,0).Count==0,"Empty roster failed");
                Check(roster.SequenceEqual(new[]{z,a}) && z.Level==128 && a.Level==200,"Roster mutated");
            });
            Run("Local backup: round-trip, recovery and invalid input", () => {
                var root=Path.Combine(Path.GetTempPath(),"PioneerPlanner-test-"+Guid.NewGuid().ToString("N"));
                try {
                    var original=new Character { Name="Backup original", ClassName="RAmar", SectionId="Yellowboze", Level=124, TargetBuild="test-target" };
                    var saves=Path.Combine(root,"Saves"); Directory.CreateDirectory(saves);
                    var charsPath=Path.Combine(saves,"characters.json");
                    File.WriteAllText(charsPath,JsonSerializer.Serialize(new[]{original}));
                    File.WriteAllText(Path.Combine(root,"language.txt"),"fr");
                    var snap=LocalBackupService.Capture(root,"fr");
                    var path=Path.Combine(root,"test.ppbackup"); LocalBackupService.Write(path,snap);
                    Check(LocalBackupService.Read(path)==snap,"Backup round-trip changed data");
                    File.WriteAllText(charsPath,"[]"); File.WriteAllText(Path.Combine(root,"language.txt"),"en");
                    var recovery=LocalBackupService.Restore(root,snap,"en");
                    Check(LocalBackupService.Capture(root,"fr")==snap,"Restore changed snapshot");
                    Check(File.ReadAllText(Path.Combine(root,"language.txt"))=="fr","Language not restored");
                    Check(LocalBackupService.Validate(LocalBackupService.Read(recovery))==0,"Previous roster not preserved");
                    Throws<InvalidDataException>(()=>LocalBackupService.Restore(root,snap with { SchemaVersion=99 },"fr"));
                    Throws<InvalidDataException>(()=>LocalBackupService.Restore(root,snap with { CharactersJson="[{}]" },"fr"));
                    Check(LocalBackupService.Capture(root,"fr")==snap,"Invalid restore altered local data");
                } finally { if(Directory.Exists(root))Directory.Delete(root,true); }
            });
            Run("Local diagnostics: privacy, snapshots, outcomes and history limit", () => {
                LocalDiagnostics.Clear();
                try {
                    var secretId = Guid.NewGuid();
                    var profile = OptimizerSetup.Manual("RAmar", "Yellowboze", 124) with {
                        CharacterId = secretId, Name = "PRIVATE-CHARACTER-NAME",
                        UnitIds = new[] { "010320", "PRIVATE-INVALID-UNIT" }
                    };
                    var c = new OptimizerConstraints(new OptimizerRequest(profile,200), OptimizerMode.Standard,
                        new MaterialAllocation(), false, new string?[] { null, "", "010320", "PRIVATE-INVALID-SLOT" });
                    var error = LocalDiagnostics.Optimizer(c, new[]{"ATP","PRIVATE-PRIORITY"}, "error",
                        ex: new IOException(@"C:\Users\PRIVATE-USER\secret.json"));
                    Check(!error.Text.Contains("PRIVATE-") && !error.Text.Contains(secretId.ToString()), "Private diagnostic fields leaked");
                    using(var doc=JsonDocument.Parse(error.Text)) {
                        var root=doc.RootElement;
                        Check(root.GetProperty("milestone").GetString()=="V1.0.1", "Diagnostic milestone mismatch");
                        Check(root.GetProperty("outcome").GetString()=="error", "Missing error status");
                        Check(root.GetProperty("input").GetProperty("characterClass").GetString()=="RAmar", "Missing class");
                        Check(root.GetProperty("error").GetProperty("type").GetString()=="IOException", "Missing error type");
                        var slots=root.GetProperty("input").GetProperty("unitSlots");
                        Check(slots[0].GetString()=="auto" && slots[1].GetString()=="free" && slots[3].GetString()=="unknown", "Slot distinction or privacy lost");
                    }
                    var goal=new[]{5,120,60,15};
                    var planner=LocalDiagnostics.Planner(0,true,true,true,0,goal,new[]{1,3},4,8,false,false,null,0,"no_exact_route");
                    goal[1]=0;
                    using(var doc=JsonDocument.Parse(planner.Text)) {
                        Check(doc.RootElement.GetProperty("input").GetProperty("targetStats")[1].GetInt32()==120,"Report mutated");
                        Check(doc.RootElement.GetProperty("outcome").GetString()=="no_exact_route","Incorrect bounded search status");
                    }
                    LocalDiagnostics.Record(()=>error);
                    LocalDiagnostics.Record(()=>planner);
                    Check(LocalDiagnostics.Snapshot("optimizer").Single()==error,"Module filter failed");
                    Check(LocalDiagnostics.Snapshot()[0]==planner,"Newest entry must be first");
                    LocalDiagnostics.Record(()=>throw new InvalidOperationException("diagnostics failure"));
                    Check(LocalDiagnostics.Snapshot().Length==2,"Failed diagnostic should not change history");
                    for(int i=0;i<LocalDiagnostics.Limit;i++) LocalDiagnostics.Record(()=>planner);
                    Check(LocalDiagnostics.Snapshot().Length==LocalDiagnostics.Limit && LocalDiagnostics.Snapshot("optimizer").Length==0,"History not bounded");
                    foreach(var key in new[]{"Diagnostics.Title","Diagnostics.Hint","Diagnostics.Empty","Diagnostics.Module.optimizer","Diagnostics.Outcome.no_exact_route"})
                        Check(Loc.T(key,true)!=key && Loc.T(key,false)!=key && Loc.T(key,true)!=Loc.T(key,false),"Missing diagnostic translation: "+key);
                } finally { LocalDiagnostics.Clear(); }
            });
            Run("Encyclopedia foundation: stable identity, bilingual search and drop references", () => {
                var index = EncyclopediaCatalog.Load(Path.Combine(data,"items_catalog.json"));
                Check(index.All.Count == 1282, "Catalog entry count changed");
                Check(index.Search().Count == 1276, "Placeholder handling changed");
                Check(index.Search(includePlaceholders:true).Count == 1282, "Diagnostic list is incomplete");
                Check(index.Search(category:"mag").Count == 66, "MAG category or placeholder count changed");
                Check(index.Find(" 023f ")?.EnglishName == "Sato", "Canonical MAG lookup failed");
                Check(index.Find("023F00")?.Id == "023F" && index.FindPacked(0x023F00)?.Id == "023F", "Packed MAG lookup failed");
                Check(index.Find("023F01") is null && index.FindPacked(-1) is null && index.FindPacked(0x1000000) is null, "Invalid packed ID accepted");
                Check(index.Find("010320")?.EnglishName == "God/Ability", "Unit ID changed");
                Check(index.Find("004500")?.EnglishName == "FROZEN SHOOTER", "Weapon lookup failed");
                Check(index.Search("agito", "weapon").Count(x => x.EnglishName == "AGITO") == 6, "Variants were merged by name");
                Check(index.Search("sato", "mag", french:true).Any(x => x.Id == "023F"), "Localized MAG search failed");
                Check(index.Find("000100")?.Parameters.GetProperty("ATPMax").GetInt32() == 55, "Parameter snapshot lost");
                Check(index.Find("000000") is null, "Uncatalogued entry should not be invented");
                using var drops = JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"drops_standard.json")));
                using var enemies = JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"enemies.json")));
                var enemyIds = enemies.RootElement.GetProperty("enemyDefinitions").EnumerateArray()
                    .Select(x => x.GetProperty("id").GetString()).ToHashSet(StringComparer.Ordinal);
                int rows = 0;
                // Structural checks only. These references do not validate actual rates or mode semantics.
                foreach (var mode in drops.RootElement.EnumerateObject())
                    foreach (var episode in mode.Value.EnumerateObject())
                        foreach (var difficulty in episode.Value.EnumerateObject())
                            foreach (var section in difficulty.Value.EnumerateObject())
                                foreach (var source in section.Value.EnumerateObject()) {
                                    Check(source.Name.StartsWith("Box-", StringComparison.Ordinal) || enemyIds.Contains(source.Name), "Unresolved drop source: " + source.Name);
                                    foreach (var row in source.Value.EnumerateArray()) {
                                        Check(episode.Name == "Episode1" || episode.Name == "Episode2", "Out-of-scope episode has data");
                                        Check(row.GetArrayLength() == 3 && index.FindPacked(row[1].GetInt32()) is { Placeholder: false }, "Unresolved item drop reference");
                                        rows++;
                                    }
                                }
                Check(rows == 22544, "Drop reference count changed");
            });
            FinishingTests(catalog);
            EncyclopediaTests(data);
            WeaponTests(data);
            ArmorTests(data);
            ShieldTests(data);
            DefensiveEffectTests(data);
            DefensiveFilterTests(data);
            DefensiveAuditTests(data);
            EncyclopediaScrollTests(data);
            UnitEncyclopediaTests(data);
            UnitFilterTests(data);
            ConsumableTests(data);
            MagCellEncyclopediaTests(data);
            CombinationEncyclopediaTests(data);
            CombinationLinkTests(data);
            AmplifierEncyclopediaTests(data);
            ItemFamilyTests(data);
            CatalogFinalAuditTests(data);
            EquipmentEligibilityTests(data);
            ClassMatrixTests(data);
            EquipmentCompatibilityAuditTests(data);
            DropReferenceTests(data);
            DropAcquisitionTests(data);
            DropCalculatedRateTests(data);
            DropTableTests(data);
            FinalAuditTests(data);
            FarmCollectionTests(data);
            CollectionBackupTests();
            BackupHardeningTests(data, catalog);
            FarmObjectiveOverviewTests(data);
            FinalErgonomicsTests(data);
            EnemyCatalogTests(data);
            EnemyWeaknessTests(data);
            EnemyFinalAuditTests(data);
            EnemyDropTests(data);
            EncyclopediaNavigationTests(data);
            EncyclopediaSplitterTests(data);
            EncyclopediaLayoutPreferencesTests();
            WindowPlacementPreferencesTests();
            InterfaceSizeTests();
            ThemeTests();
            HomeOverviewTests(data);
            CharacterErgonomicsTests(data);
            CharacterSheetWindowTests();
            HomeWindowTests();
            ReferenceWindowTests(data);
            TechniqueGuideTests(data);
            TechniqueSimulationTests(data);
            DisplayPreferencesTests(data);
            InterfacePreferencesResetTests();
            Run("Drops: localized unit fractions, rounding and exact raw identity", () =>
            {
                Check(DropPresentation.FormatUnitRate("7/16384", true) == "≈ 1/2340,57", "French unit rate");
                Check(DropPresentation.FormatUnitRate("7/16384", false) == "≈ 1/2340.57", "English unit rate");
                Check(DropPresentation.FormatUnitRate("1/2", false) == "1/2", "Unit rate changed");
                Check(DropPresentation.FormatUnitRate("7/8", false) == "≈ 1/1.14", "High raw rate");
                Check(DropPresentation.FormatUnitRate("2/5", true) == "1/2,5", "Exact decimal rate");
                Check(DropPresentation.FormatUnitRate("7/2147483648", false) == "≈ 1/306783378.29", "Int64 rate");
                Check(DropPresentation.FormatUnitRate("0/5", false) == "0/5", "Invalid input fallback");
                var row = new DropReference("example", 1, "Normal", "Greennill", "Box-example", "7/16384", "example");
                Check(row.RawRate == row.Fraction && row.DisplayRateNote.Contains(row.Fraction) && row.DisplayRateNote.Contains(row.RateNote), "Raw rate or DAR tooltip lost");
                foreach (var key in new[] { "Drops.UnitRate", "Drops.OriginalFraction" })
                    Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing rate translation");
            });
            Run("Stable identifiers and feeding tables", () => Constants(catalog, tables));
            Run("Simulator state and limits", () => Simulator(tables));
            Run("Recipe catalog V15.5.5 baseline", () =>
            {
                Check(recipes.Length == 1962, "Recipe count changed");
                Check(recipes.Count(r => r.FinalStats.Sum() == 100) == 569, "Level 100 count changed");
                Check(recipes.Count(r => r.FinalStats.Sum() == 200) == 1393, "Level 200 count changed");
                Check(recipes.Sum(r => r.Steps.Sum(s => (long)s.Quantity)) == 2133083, "Feeding operation count changed");
            });
            var reference = recipes.Single(r => r.Id == "sato-physical-100-u0");
            Run("Known Sato route: 551 feeds / 83,700 meseta", () => KnownRoute(reference, catalog, tables));
            RouteProgressTests(recipes,reference,catalog,tables);
            RouteTrackerWindowTests(reference,catalog,tables);
            Run("All recipes: final form, stats, ordered PB, cost and feed count", () => AllRecipes(recipes, catalog, tables));
            Run("Invalid recipe rejection", () =>
            {
                var invalid = reference with { FinalStats = new[] { 4, 51, 45, 0 } };
                Throws<ArgumentException>(() => MagRecipeValidator.Replay(invalid, catalog, tables));
                Check(!MagRecipeSelection.ReplayExact(invalid, catalog, tables).Found, "Invalid recipe accepted");
            });
            Run("Planner: exact recipe, fixed owner and constraints", () => Planner(reference, catalog, tables));
            Run("Planner: bounded search and cancellation", () => Search(catalog, tables));
            Run("Route accounting and rare-form transfer rule", RouteAccounting);
            Run("Save/load, undo snapshots, batch metadata and legacy fallback", () => Persistence(catalog));
            Run("French and English localization (no preference changes)", Translations);
            Run("Optimizer: profile snapshots and level validation", OptimizerInputs);
            Run("Character: material inference and round-trip", () => CharacterMaterials(data));
            Run("Character: all 2400 level records and progression consistency", () => CharacterCatalog(data));
            Run("Character: all levels, material budgets and profile persistence", () => CharacterAllLevels(data));
            Run("Character: GameCube reference checkpoints and raw growth", () => CharacterGameCubeReference(data));
            Run("Optimizer: immutable material budget and projection", () => OptimizerMaterialBudget(data, catalog));
            Run("Optimizer: Mag constraints, bonuses and projection", () => OptimizerMagProjection(data));
            Run("Optimizer: unit slots, bonuses and capped TP projection", () => OptimizerUnitProjection(data, catalog));
            Run("Optimizer: automatic builds, locked resources and cancellation", () => OptimizerAutomatic(data, catalog));
            Run("Optimizer: conditional cap milestones and reserve", () => CapMilestones(data, catalog));
            Run("Optimizer: verified rare Mag forms and locked resources", () => RareOptimizer(data, catalog, tables, recipes));
            Run("Planner: primary owner and level-99 rare transfer", () => LateRareTransfer(catalog, tables, recipes));
            Run("Planner: Sato / HUmar Viridia exact goal", () => SatoTransferRegression(catalog, tables, recipes));
            Run("Planner: long free route improvement and exact replay", () => LongFreeRoute(catalog, tables));
            Run("Planner: FOmarl Whitill low-DEF exact goal and fallback", () => LowDefFreeRoute(catalog, tables));
            Run("Planner: practical rare tail, exact Sato and restricted foods", () => RareTail(catalog, tables, recipes));
            Run("Planner: expensive Trimate tail and practical score", () => PremiumTail(catalog, tables, recipes));
            Run("Simulator: cell requirements, permanent forms and save roundtrip", () => CellEvolution(catalog, tables));
            Run("Optimizer: comparison snapshots, budgets and profile isolation", () => CompareBuilds(data, catalog));
            Run("Optimizer: long-term horizon and immutable level previews", () => LongTerm(data, catalog));
            Run("Character: HP/TP level-200 references and direct unit bonuses", () => VitalReferences(data, catalog));
            Run("Optimizer: build file roundtrip, validation and text report", () => BuildFiles(data, catalog));
            Run("Optimizer: exact fixed-Mag material allocation and local refinement", () => SearchRefinement(data, catalog));
            Run("Character: attached target build preserves actual progress", () => CharacterTargetBuild(data, catalog));
            Run("Optimizer: consistent new-Mag route eligibility and target review", () => FinalOptimizerIntegration(data, catalog));
            NavigationSessionTests();
            CharacterWriteSafetyTests();
            CharacterSaveValidationTests();
            ExportAndIdentitySafetyTests();
            MagTransferModelTests(catalog, tables, recipes);
        }
        catch (Exception ex)
        {
            failures++;
            Console.Error.WriteLine("FATAL: " + ex);
        }
        finally
        {
            app?.Shutdown();
        }
        Console.WriteLine($"\nRESULT: {passed} groups passed, {failures} failed.");
        return failures == 0 ? 0 : 1;
    }

    // Integer display reference: GameFAQs GC Max Stats FAQ (2003).
    // FOnewm level 1 EVP = 50, corroborated by the 2003 Jeuxvideo.com table.
    // RAmarl level 1 DFP = 13 is a retained baseline, disputed by GC guides (18).
    // See Tests/CharacterStatsAudit.md. Intermediate levels are not externally certified.
    private static void CharacterGameCubeReference(string data)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes").EnumerateArray().ToArray();
        string[] keys = { "HP", "TP", "ATP", "DFP", "MST", "ATA", "EVP", "LCK" };
        var reference = new (string Name, int[] Level1, int[] Level200, int[] Caps)[]
        {
            ("HUmar", new[] { 40, 29, 45, 17, 29, 68, 45, 10 }, new[] { 1420, 793, 943, 422, 594, 174, 682, 10 }, new[] { 1397, 579, 732, 200, 756, 100 }),
            ("HUnewearl", new[] { 38, 40, 40, 22, 40, 63, 60, 10 }, new[] { 1308, 1084, 835, 538, 885, 147, 666, 10 }, new[] { 1237, 589, 1177, 199, 811, 100 }),
            ("HUcast", new[] { 44, 0, 45, 18, 0, 64, 35, 10 }, new[] { 1762, 0, 1146, 501, 0, 158, 585, 10 }, new[] { 1639, 601, 0, 191, 660, 100 }),
            ("HUcaseal", new[] { 44, 0, 45, 18, 0, 71, 35, 10 }, new[] { 1380, 0, 901, 399, 0, 184, 777, 10 }, new[] { 1301, 525, 0, 218, 877, 100 }),
            ("RAmar", new[] { 29, 20, 23, 13, 20, 80, 36, 10 }, new[] { 1520, 704, 806, 359, 505, 230, 639, 10 }, new[] { 1260, 515, 665, 249, 715, 100 }),
            ("RAmarl", new[] { 29, 20, 23, 13, 20, 72, 36, 10 }, new[] { 1315, 931, 743, 426, 732, 216, 798, 10 }, new[] { 1145, 577, 1031, 241, 900, 100 }),
            ("RAcast", new[] { 33, 0, 30, 18, 0, 75, 31, 10 }, new[] { 1964, 0, 859, 505, 0, 199, 626, 10 }, new[] { 1350, 606, 0, 224, 699, 100 }),
            ("RAcaseal", new[] { 31, 0, 25, 23, 0, 77, 31, 10 }, new[] { 1890, 0, 775, 562, 0, 208, 713, 10 }, new[] { 1175, 688, 0, 231, 787, 100 }),
            ("FOmar", new[] { 29, 79, 16, 10, 53, 63, 35, 10 }, new[] { 1175, 1783, 753, 321, 990, 138, 551, 10 }, new[] { 1002, 470, 1340, 163, 651, 100 }),
            ("FOmarl", new[] { 29, 79, 16, 10, 53, 63, 35, 10 }, new[] { 1273, 1699, 721, 351, 934, 144, 513, 10 }, new[] { 872, 498, 1284, 170, 588, 100 }),
            ("FOnewm", new[] { 27, 90, 16, 7, 60, 61, 50, 10 }, new[] { 1232, 1945, 613, 408, 1098, 128, 531, 10 }, new[] { 814, 463, 1500, 180, 679, 100 }),
            ("FOnewearl", new[] { 27, 87, 13, 13, 58, 61, 53, 10 }, new[] { 1148, 2098, 483, 334, 1200, 133, 735, 10 }, new[] { 583, 390, 1750, 186, 883, 100 }),
        };
        int comparisons = 0, growth = 0;
        foreach (var r in reference)
        {
            var cls = classes.Single(c => c.GetProperty("class").GetString() == r.Name);
            var levels = cls.GetProperty("levels").EnumerateArray().ToArray();
            void Compare(JsonElement actual, string[] statKeys, int[] expected, string context)
            {
                for (int i = 0; i < statKeys.Length; i++)
                {
                    string k = statKeys[i];
                    Check(actual.GetProperty(k).GetInt32() == expected[i], $"GameCube reference mismatch: {r.Name} {context} {k}; expected {expected[i]}");
                    comparisons++;
                }
            }
            Compare(levels[0].GetProperty("statsDisplay"), keys, r.Level1, "level 1");
            Compare(levels[199].GetProperty("statsDisplay"), keys, r.Level200, "level 200");
            Compare(cls.GetProperty("maxStatsDisplay"), keys.Skip(2).ToArray(), r.Caps, "class cap");
            // Structural check only: stored gains must reproduce each stored raw stat.
            var previous = cls.GetProperty("baseStatsRaw");
            foreach (var level in levels)
            {
                var current = level.GetProperty("statsRaw");
                var delta = level.GetProperty("deltaRaw");
                foreach (var stat in current.EnumerateObject())
                {
                    Check(stat.Value.GetInt32() - previous.GetProperty(stat.Name).GetInt32() == delta.GetProperty(stat.Name).GetInt32(), $"Raw growth mismatch: {r.Name} level {level.GetProperty("level").GetInt32()} {stat.Name}");
                    growth++;
                }
                previous = current;
            }
        }
        Check(comparisons == 264 && growth == 16800, "Unexpected reference or growth check count");
        Console.WriteLine($"  {comparisons}/264 reference and baseline values matched");
        Console.WriteLine($"  {growth}/16800 raw growth entries checked (internal consistency)");
    }

    // Structural consistency only: the catalog still requires independent GameCube verification.
    private static void CharacterCatalog(string data)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes").EnumerateArray().ToArray();
        Check(classes.Select(c => c.GetProperty("class").GetString()).OrderBy(x => x).SequenceEqual(GameConstants.Classes.OrderBy(x => x)), "Missing, duplicate or unexpected class");
        string[] keys = { "ATP", "DFP", "MST", "ATA", "EVP", "LCK", "HP", "TP" };
        int count = 0;
        foreach (var cls in classes)
        {
            string name = cls.GetProperty("class").GetString()!;
            var levels = cls.GetProperty("levels").EnumerateArray().ToArray();
            var caps = cls.GetProperty("maxStatsDisplay");
            Check(levels.Length == 200, "Missing level records: " + name);
            foreach (string key in keys.Take(6)) Check(caps.GetProperty(key).GetInt32() >= 0, "Invalid class cap: " + name + " " + key);
            for (int i = 0; i < levels.Length; i++)
            {
                var entry = levels[i]; var stats = entry.GetProperty("statsDisplay");
                int level = i + 1; string context = name + " level " + level;
                Check(entry.GetProperty("level").GetInt32() == level, "Unexpected level index: " + context);
                foreach (string key in keys)
                {
                    int value = stats.GetProperty(key).GetInt32();
                    Check(value >= 0, "Negative natural stat: " + context + " " + key);
                    if (caps.TryGetProperty(key, out var cap)) Check(value <= cap.GetInt32(), "Natural stat above class cap: " + context + " " + key);
                    if (i > 0) Check(value >= levels[i-1].GetProperty("statsDisplay").GetProperty(key).GetInt32(), "Decreasing natural stat: " + context + " " + key);
                }
                bool android = MaterialInference.IsAndroid(name);
                int mst = stats.GetProperty("MST").GetInt32();
                int expectedTp = android ? 0 : (int)((name.StartsWith("FO", StringComparison.Ordinal) ? 1.5 : 1.0) * (mst + level - 1));
                Check(stats.GetProperty("TP").GetInt32() == expectedTp, "TP inconsistent with current catalog formula: " + context);
                if (android) Check(mst == 0 && caps.GetProperty("MST").GetInt32() == 0, "Android MST must be zero: " + context);
                long exp = entry.GetProperty("exp").GetInt64();
                long next = entry.GetProperty("expToNext").GetInt64();
                Check(exp >= 0 && next >= 0, "Invalid EXP: " + context);
                if (i == 0) Check(exp == 0, "Initial EXP not zero: " + name);
                if (i == 199) Check(next == 0, "Level 200 must have no next level: " + name);
                else Check(next > 0 && levels[i+1].GetProperty("exp").GetInt64() - exp == next, "EXP progression inconsistent: " + context);
                count++;
            }
        }
        Check(count == 2400, "Unexpected catalog record count");
        Console.WriteLine($"  {count}/2400 level records checked (internal consistency)");
    }

    private static void CharacterAllLevels(string data)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        int count = 0;
        foreach (var cls in doc.RootElement.GetProperty("classes").EnumerateArray())
        {
            string name = cls.GetProperty("class").GetString()!;
            bool android = MaterialInference.IsAndroid(name);
            int budget = MaterialInference.CommonLimit(name);
            var caps = cls.GetProperty("maxStatsDisplay");
            foreach (var entry in cls.GetProperty("levels").EnumerateArray())
            {
                int level = entry.GetProperty("level").GetInt32();
                var natural = entry.GetProperty("statsDisplay");
                var profile = new Character { Name = "Regression", ClassName = name, SectionId = "Yellowboze", Level = level,
                    MagDef = 5, MagPow = 120, MagDex = 60, MagMind = 15, UnitIds = new[] { "0300", "", "0301", "" } };
                foreach (var expected in new[] { new int[7], new[] { 10, android ? 0 : 12, 8, 6, 4, 125, android ? 0 : 125 }, new[] { budget, 0, 0, 0, 0, 125, android ? 0 : 125 } })
                {
                    string context = name + " level " + level + " materials " + string.Join(",", expected);
                    MaterialInference.Apply(profile, expected);
                    var raw = MaterialInference.SuggestedStats(profile, natural, caps);
                    Check(MaterialInference.TryInfer(name, level, natural, caps, raw, out var inferred, out _, out _) && inferred.SequenceEqual(expected), "Raw material round-trip failed: " + context);
                    var displayed = (int[])raw.Clone();
                    for (int i = 0; i < 5; i++) displayed[i] = Math.Min(displayed[i], caps.GetProperty(MaterialInference.Keys[i]).GetInt32());
                    Check(MaterialInference.TryInfer(name, level, natural, caps, displayed, out var retained, out _, out _, expected) && retained.SequenceEqual(expected), "Known materials lost at displayed cap: " + context);
                    var saved = JsonSerializer.Deserialize<Character>(JsonSerializer.Serialize(profile))!;
                    Check(saved.Id == profile.Id && saved.ClassName == name && saved.SectionId == profile.SectionId && saved.Level == level && MaterialInference.Read(saved).SequenceEqual(expected), "Profile save round-trip failed: " + context);
                    var snapshot = OptimizerSetup.FromCharacter(saved);
                    Check(snapshot.PowerMaterials == expected[0] && snapshot.MindMaterials == expected[1] && snapshot.DefenseMaterials == expected[2] && snapshot.EvadeMaterials == expected[3] && snapshot.LuckMaterials == expected[4] && snapshot.HpMaterials == expected[5] && snapshot.TpMaterials == expected[6], "Optimizer material snapshot changed: " + context);
                    Check(snapshot.MagDef == 5 && snapshot.MagPow == 120 && snapshot.MagDex == 60 && snapshot.MagMind == 15 && snapshot.UnitIds.SequenceEqual(profile.UnitIds), "Gear snapshot changed: " + context);
                    saved.UnitIds[0] = "changed";
                    Check(snapshot.UnitIds[0] == profile.UnitIds[0], "Optimizer shares mutable unit array: " + context);
                    count++;
                }
            }
        }
        Check(count == 7200, "Unexpected number of material scenarios");
        Console.WriteLine($"  {count}/7200 character scenarios checked");
    }

    private static void CharacterMaterials(string data)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        foreach (var cls in doc.RootElement.GetProperty("classes").EnumerateArray())
        {
            string name = cls.GetProperty("class").GetString()!;
            var natural = cls.GetProperty("levels").EnumerateArray().First(x => x.GetProperty("level").GetInt32() == 1).GetProperty("statsDisplay");
            var caps = cls.GetProperty("maxStatsDisplay");
            bool android = MaterialInference.IsAndroid(name);
            var c = new Character { ClassName = name, Level = 1 };
            int[] expected = { 2, android ? 0 : 3, 4, 5, 6, 7, android ? 0 : 8 };
            MaterialInference.Apply(c, expected);
            var stats = MaterialInference.SuggestedStats(c,natural,caps);
            Check(MaterialInference.TryInfer(name,1,natural,caps,stats,out var inferred,out _,out _), "Valid material stats rejected: " + name);
            Check(expected.SequenceEqual(inferred), "Material round-trip mismatch: " + name);
            var saved = JsonSerializer.Deserialize<Character>(JsonSerializer.Serialize(c))!;
            Check(MaterialInference.Read(saved).SequenceEqual(expected), "Saved material counts changed");
            var invalid = (int[])stats.Clone(); invalid[0]++;
            Check(!MaterialInference.TryInfer(name,1,natural,caps,invalid,out _,out var error,out int field) && error=="L097" && field==0, "Odd ATP difference accepted");
            invalid = (int[])stats.Clone(); invalid[5]=natural.GetProperty("HP").GetInt32()+252;
            Check(!MaterialInference.TryInfer(name,1,natural,caps,invalid,out _,out error,out _) && error=="L098", "126 HP materials accepted");
            if(android) { invalid=(int[])stats.Clone(); invalid[1]=2; Check(!MaterialInference.TryInfer(name,1,natural,caps,invalid,out _,out _,out _), "Android MST accepted"); }
        }
        // Real HUmar level-200 cap and a synthetic odd cap difference.
        var humar=doc.RootElement.GetProperty("classes").EnumerateArray().First(x=>x.GetProperty("class").GetString()=="HUmar");
        var base200=humar.GetProperty("levels").EnumerateArray().First(x=>x.GetProperty("level").GetInt32()==200).GetProperty("statsDisplay");
        var caps200=humar.GetProperty("maxStatsDisplay");
        var profile=new Character { ClassName="HUmar", Level=200 };
        var actual=MaterialInference.SuggestedStats(profile,base200,caps200);
        int atpCap=caps200.GetProperty("ATP").GetInt32();
        int minimum=(atpCap-base200.GetProperty("ATP").GetInt32()+1)/2;
        actual[0]=atpCap;
        Check(MaterialInference.TryInfer("HUmar",200,base200,caps200,actual,out var inferredCap,out _,out _) && inferredCap[0]==minimum, "ATP at cap rejected");
        actual[0]=atpCap+1;
        Check(!MaterialInference.TryInfer("HUmar",200,base200,caps200,actual,out _,out var oddError,out int oddIndex)
            && oddError=="L097" && oddIndex==0, "Odd raw ATP above cap accepted");
        actual[0]=atpCap+2;
        Check(MaterialInference.TryInfer("HUmar",200,base200,caps200,actual,out inferredCap,out _,out _) &&
            inferredCap[0]==minimum+1, "Valid raw ATP above cap rejected");
        actual[0]=atpCap;
        var preferred=new[] { minimum+2,0,0,0,0,0,0 };
        Check(MaterialInference.TryInfer("HUmar",200,base200,caps200,actual,out inferredCap,out _,out _,preferred) && inferredCap[0]==minimum+2, "Compatible saved capped materials lost");
        // A capped displayed stat must not erase the actual material investment.
        int fullBudget=MaterialInference.CommonLimit("HUmar");
        int baseAtp=base200.GetProperty("ATP").GetInt32();
        int[] allPower={fullBudget,0,0,0,0,0,0};
        MaterialInference.Apply(profile,allPower);
        var raw=MaterialInference.SuggestedStats(profile,base200,caps200);
        Check(raw[0]==baseAtp+2*fullBudget && raw[0]>atpCap, "Suggested ATP clipped to cap");
        Check(MaterialInference.TryInfer("HUmar",200,base200,caps200,raw,out var roundTrip,out _,out _) && roundTrip.SequenceEqual(allPower), "Full material investment lost on import");
        Check(fullBudget-roundTrip.Take(5).Sum()==0, "Consumed material budget incorrectly refunded");
        var reloaded=JsonSerializer.Deserialize<Character>(JsonSerializer.Serialize(profile))!;
        Check(MaterialInference.SuggestedStats(reloaded,base200,caps200)[0]==raw[0], "Raw ATP lost after save/load");
        var draft=new[] {fullBudget-1,0,0,0,0,0,0};
        Check(MaterialInference.SuggestedStats(profile,base200,caps200,draft)[0]==baseAtp+2*(fullBudget-1), "Unsaved draft ignored");
        var capped=(int[])raw.Clone(); capped[0]=atpCap;
        Check(MaterialInference.TryInfer("HUmar",200,base200,caps200,capped,out var minCounts,out _,out _), "Capped ATP rejected");
        Check(minCounts[0]==minimum, "Unknown capped ATP should estimate the minimum");
        Check(MaterialInference.TryInfer("HUmar",200,base200,caps200,capped,out var direct,out _,out _,allPower) && direct.SequenceEqual(allPower), "Direct capped import refunded known materials");
        // If a prior capped count conflicts with newly entered stats, infer the valid minimum instead.
        capped[2]+=2;
        Check(MaterialInference.TryInfer("HUmar",200,base200,caps200,capped,out var mixed,out _,out _,allPower) && mixed[0]==minimum && mixed[2]==1 && mixed.Take(5).Sum()<=fullBudget, "Conflicting capped counts exceed budget");
        Check(raw[0]-atpCap==baseAtp+2*fullBudget-atpCap, "Raw excess points changed");
        actual[0]=base200.GetProperty("ATP").GetInt32()+502;
        Check(!MaterialInference.TryInfer("HUmar",200,base200,caps200,actual,out _,out var capError,out _) && capError=="L098", "Material limit bypassed");
        using var oddCaps=JsonDocument.Parse("{\"ATP\":"+(atpCap-1)+",\"MST\":"+caps200.GetProperty("MST").GetInt32()+",\"DFP\":"+caps200.GetProperty("DFP").GetInt32()+",\"EVP\":"+caps200.GetProperty("EVP").GetInt32()+",\"LCK\":"+caps200.GetProperty("LCK").GetInt32()+"}");
        actual[0]=atpCap-1;
        Check(MaterialInference.TryInfer("HUmar",200,base200,oddCaps.RootElement,actual,out inferredCap,out _,out _) && inferredCap[0]==minimum, "Odd cap difference did not round up");
        foreach (var key in new[] { "Identity", "ImportHint", "CalculateSave", "ImportInstructions", "BaseStat", "IncompatibleStat" })
            Check(Loc.T("Character."+key,true)!="Character."+key && Loc.T("Character."+key,false)!="Character."+key, "Missing character translation: "+key);
    }

    private static void OptimizerMaterialBudget(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var zero = new MaterialAllocation();
        foreach (var cls in GameConstants.Classes)
        {
            var p = OptimizerSetup.Manual(cls, "Viridia", 1);
            int limit = MaterialInference.CommonLimit(cls);
            bool android = MaterialInference.IsAndroid(cls);
            Check(OptimizerMaterials.TryBudget(p, zero, out var blank) && blank!.CommonRemaining == limit && blank.HpRemaining == 125 && blank.TpRemaining == (android ? 0 : 125), "Blank budget: " + cls);
            Check(OptimizerMaterials.TryBudget(p, new(Power: limit, HP: 125, TP: android ? 0 : 125), out var full) && full!.CommonRemaining == 0 && full.HpRemaining == 0 && full.TpRemaining == 0, "Full budget: " + cls);
            Check(!OptimizerMaterials.TryBudget(p, new(Power: limit + 1), out _), "Common overflow accepted");
            Check(!OptimizerMaterials.TryBudget(p, new(HP: 126), out _), "HP overflow accepted");
            Check(!OptimizerMaterials.TryBudget(p, new(TP: 126), out _), "TP overflow accepted");
            Check(!OptimizerMaterials.TryBudget(p, new(Power: -1), out _), "Negative draft accepted");
            Check(!OptimizerMaterials.TryBudget(p with { PowerMaterials = -1 }, zero, out _), "Negative consumed accepted");
            Check(!OptimizerMaterials.TryBudget(p, new(Power: int.MaxValue, Defense: int.MaxValue), out _), "Overflow accepted");
            if (android) {
                Check(!OptimizerMaterials.TryBudget(p, new(Mind: 1), out _), "Android Mind accepted");
                Check(!OptimizerMaterials.TryBudget(p, new(TP: 1), out _), "Android TP accepted");
            }
            var existing = p with { PowerMaterials = limit, HpMaterials = 125 };
            Check(OptimizerMaterials.TryBudget(existing, zero, out var retained) && retained!.CommonRemaining == 0, "Consumed materials disappeared");
            Check(!OptimizerMaterials.TryBudget(existing, new(Defense: 1), out _), "Redistributed consumed materials");
        }
        var humar = OptimizerSetup.Manual("HUmar", "Viridia", 1) with { PowerMaterials = 250 };
        var constraints = new OptimizerConstraints(new(humar, 200), OptimizerMode.Standard, zero, false, OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var atp = OptimizerMaterials.Project(constraints, classes).Single(r => r.Stat == "ATP");
        Check(atp.Natural == 943 && atp.ConsumedBonus == 500 && atp.Raw == 1443 && atp.Effective == 1397 && atp.Excess == 46, "HUmar overflow projection wrong");
        var draft = constraints with { Request = new(humar with { PowerMaterials = 100 }, 200), Additional = new(Power: 150) };
        var projected = OptimizerMaterials.Project(draft, classes).Single(r => r.Stat == "ATP");
        Check(projected.ConsumedBonus == 200 && projected.PlannedBonus == 300 && projected.Excess == 46 && draft.Request.Profile.PowerMaterials == 100, "Draft mutated consumed counts");
        // All eight displayed stats must match the natural baseline without materials.
        foreach (var cls in classes.EnumerateArray())
        {
            string name = cls.GetProperty("class").GetString()!;
            var blank = OptimizerSetup.Manual(name, "Viridia", 1);
            foreach (var level in cls.GetProperty("levels").EnumerateArray())
            {
                int lv = level.GetProperty("level").GetInt32();
                var rows = OptimizerMaterials.Project(constraints with { Request = new(blank, lv) }, classes);
                Check(rows.Count == 8 && rows.All(r => r.Effective == level.GetProperty("statsDisplay").GetProperty(r.Stat).GetInt32()), "Projection baseline: " + name + " " + lv);
            }
        }
        var tpDraft = constraints with { Request = new(humar with { PowerMaterials = 0, MindMaterials = 10, TpMaterials = 5 }, 200), Additional = new(Mind: 100, TP: 10) };
        var tp = OptimizerMaterials.Project(tpDraft, classes).Single(r => r.Stat == "TP");
        Check(tp.Natural == 793 && tp.ConsumedBonus == 30 && tp.PlannedBonus == 138 && tp.Effective == 961 && tp.Cap == null, "HUmar TP/MST projection wrong");
        var force = constraints with { Request = new(OptimizerSetup.Manual("FOnewearl", "Viridia", 1), 200), Additional = new(Mind: 10, TP: 5) };
        var forceTp = OptimizerMaterials.Project(force, classes).Single(r => r.Stat == "TP");
        Check(forceTp.Effective == 2138 && forceTp.PlannedBonus == 40, "Force TP factor wrong");
        var androidCase = constraints with { Request = new(OptimizerSetup.Manual("HUcast", "Viridia", 1), 200) };
        Check(OptimizerMaterials.Project(androidCase, classes).Single(r => r.Stat == "TP").Effective == 0, "Android TP must stay zero");
        Check(OptimizerMaterials.DefaultSlots(OptimizerMode.Standard).SequenceEqual(new string?[] { "010320", "010320", "010341", "" }), "Standard preset changed");
        Check(OptimizerMaterials.DefaultSlots(OptimizerMode.MaxStats).All(x => x is null), "Max Stats must allow auto units");
        Check(OptimizerMaterials.DefaultSlots(OptimizerMode.Custom).All(x => x == ""), "Custom preset not free");
        Check(catalog.GetProperty(OptimizerMaterials.GodAbility).GetProperty("name").GetProperty("en").GetString() == "God/Ability", "God/Ability ID mismatch");
        Check(catalog.GetProperty(OptimizerMaterials.GodBattle).GetProperty("name").GetProperty("en").GetString() == "God/Battle", "God/Battle ID mismatch");
    }

    private static void OptimizerMagProjection(string data)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var mag = new OptimizerMag(5, 100, 45, 50);
        Check(OptimizerMags.IsValid(mag) && OptimizerMags.Level(mag) == 200, "Valid Mag rejected");
        Check(OptimizerMags.IsValid(new(5, 0, 0, 0)), "Initial Mag rejected");
        foreach (var invalid in new OptimizerMag[] { new(0,0,0,0), new(4,196,0,0), new(5,196,0,0), new(5,-1,0,0), new(int.MaxValue,int.MaxValue,0,0) })
            Check(!OptimizerMags.IsValid(invalid), "Invalid Mag accepted");
        var p = OptimizerSetup.Manual("HUmar", "Viridia", 1) with { PowerMaterials = 250, MagDef = 5, MagPow = 100, MagDex = 45, MagMind = 50 };
        var c = new OptimizerConstraints(new(p, 200), OptimizerMode.Standard, new(), false, OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        Check(OptimizerMags.Resolve(c) == null, "Unlocked preview must not assume a Mag");
        var locked = c with { KeepMag = true };
        Check(OptimizerMags.Resolve(locked) == mag, "Saved Mag not retained");
        Throws<ArgumentException>(() => OptimizerMags.Resolve(locked, new(5,195,0,0)));
        Throws<ArgumentException>(() => OptimizerMags.Resolve(c, new(5,196,0,0)));
        var rows = OptimizerMags.Project(locked, classes);
        var atp = rows.Single(r => r.Stat == "ATP");
        Check(atp.Raw == 1643 && atp.Effective == 1397 && atp.Excess == 246 && atp.MagBonus == 200, "ATP Mag projection incorrect");
        Check(rows.Single(r => r.Stat == "DFP").MagBonus == 5, "DEF factor incorrect");
        Check(rows.Single(r => r.Stat == "ATA").MagBonus == 22.5, "DEX precision lost");
        Check(rows.Single(r => r.Stat == "TP").Effective == 893, "Indirect TP bonus incorrect");
        var cappedMind = c with { Request = new(p with { PowerMaterials = 0, MindMaterials = 60 }, 200) };
        var cappedTp = OptimizerMags.Project(cappedMind, classes, mag).Single(r => r.Stat == "TP");
        Check(cappedTp.Effective == 931 && cappedTp.MagBonus == 18, "TP must use capped MST");
        var force = c with { Request = new(OptimizerSetup.Manual("FOnewearl", "Viridia", 1), 200) };
        Check(OptimizerMags.Project(force, classes, mag).Single(r => r.Stat == "TP").MagBonus == 150, "Force TP factor incorrect");
        var android = c with { Request = new(OptimizerSetup.Manual("HUcast", "Viridia", 1), 200) };
        Check(OptimizerMags.Project(android, classes, mag).Where(r => r.Stat is "MST" or "TP").All(r => r.Effective == 0 && r.MagBonus == 0), "Android MST/TP bonus applied");
        foreach (var cls in classes.EnumerateArray())
        {
            var profile = OptimizerSetup.Manual(cls.GetProperty("class").GetString()!, "Viridia", 1);
            foreach (var level in cls.GetProperty("levels").EnumerateArray())
            {
                var test = c with { Request = new(profile, level.GetProperty("level").GetInt32()) };
                var baseline = OptimizerMaterials.Project(test, classes);
                var blank = OptimizerMags.Project(test, classes);
                Check(blank.Count == 8 && blank.Zip(baseline).All(pair => pair.First.Stat == pair.Second.Stat && pair.First.Effective == pair.Second.Effective && pair.First.MagBonus == 0), "No-Mag baseline changed");
                var projected = OptimizerMags.Project(test, classes, mag);
                Check(projected.Count == 8 && projected.All(r => r.Raw >= r.Effective && r.Excess == r.Raw-r.Effective && (!r.Cap.HasValue || r.Effective <= r.Cap.Value)), "Mag projection exceeds cap");
            }
        }
        foreach (var key in new[] { "NewMagPending", "LockedMag", "InvalidMag" })
            Check(Loc.T("Optimizer."+key,true)!="Optimizer."+key && Loc.T("Optimizer."+key,false)!="Optimizer."+key, "Missing Mag optimizer translation: "+key);
    }

    private static void OptimizerUnitProjection(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        var p = OptimizerSetup.Manual("HUmar", "Viridia", 1);
        var c = new OptimizerConstraints(new(p, 200), OptimizerMode.Standard, new(), false,
            OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var rows = OptimizerUnits.Project(c, classes, units);
        foreach (var stat in new[] { "ATP", "DFP", "MST", "EVP", "LCK" })
            Check(rows.Single(r => r.Stat == stat).UnitBonus == 40, "Two God/Ability: " + stat);
        Check(rows.Single(r => r.Stat == "ATA").UnitBonus == 4, "God/Ability ATA");
        Check(rows.Single(r => r.Stat == "TP").Effective == 833, "Indirect TP from units");
        Check(rows.Single(r => r.Stat == "HP").UnitBonus == 0, "Ability adds HP");
        var hp = c with { UnitSlots = new string?[] { "010320", "010320", "010341", "010313" } };
        Check(OptimizerUnits.Project(hp, classes, units).Single(r => r.Stat == "HP").Effective == 1500, "God/HP bonus");
        var special = c with { UnitSlots = new string?[] { "010341", "010346", "", null } };
        Check(OptimizerUnits.Project(special, classes, units).All(r => r.UnitBonus == 0), "Special effects counted as stats");
        var capped = c with { Request = new(p with { PowerMaterials = 250, MindMaterials = 0 }, 200) };
        Check(OptimizerUnits.Project(capped, classes, units).Single(r => r.Stat == "ATP").Excess == 86, "Consumed and unit excess lost");
        var mag = new OptimizerMag(5, 95, 50, 50);
        var withMag = OptimizerUnits.Project(c, classes, units, mag);
        Check(withMag.Single(r => r.Stat == "MST").Effective == 732 && withMag.Single(r => r.Stat == "TP").Effective == 931 && withMag.Single(r => r.Stat == "TP").UnitBonus == 38, "TP must use capped MST with Mag and units");
        var force = c with { Request = new(OptimizerSetup.Manual("FOnewearl", "Viridia", 1), 200) };
        Check(OptimizerUnits.Project(force, classes, units).Single(r => r.Stat == "TP").UnitBonus == 60, "Force indirect TP");
        var android = c with { Request = new(OptimizerSetup.Manual("HUcast", "Viridia", 1), 200), UnitSlots = new string?[] { "010320", "010317", "010307", "010313" } };
        Check(OptimizerUnits.Project(android, classes, units).Where(r => r.Stat is "MST" or "TP").All(r => r.Effective == 0 && r.UnitBonus == 0), "Android MST/TP unit bonus");
        Throws<ArgumentException>(() => OptimizerUnits.Project(c with { UnitSlots = new string?[] { "missing", "", "", "" } }, classes, units));
        Throws<ArgumentException>(() => OptimizerUnits.Project(c with { UnitSlots = new string?[] { "" } }, classes, units));
        foreach (var cls in classes.EnumerateArray())
        {
            var profile = OptimizerSetup.Manual(cls.GetProperty("class").GetString()!, "Viridia", 1);
            foreach (var level in cls.GetProperty("levels").EnumerateArray())
            {
                var test = c with { Request = new(profile, level.GetProperty("level").GetInt32()) };
                var baseline = OptimizerMags.Project(test, classes, mag);
                var empty = OptimizerUnits.Project(test with { UnitSlots = new string?[] { "", null, "", null } }, classes, units, mag);
                Check(empty.Count == 8 && empty.Zip(baseline).All(pair => pair.First.Stat == pair.Second.Stat && pair.First.Raw == pair.Second.Raw && pair.First.Effective == pair.Second.Effective && pair.First.UnitBonus == 0), "Empty/auto slots changed projection");
                var projected = OptimizerUnits.Project(test, classes, units, mag);
                Check(projected.Count == 8 && projected.All(r => r.Raw >= r.Effective && r.Excess == r.Raw-r.Effective && (!r.Cap.HasValue || r.Effective <= r.Cap.Value)), "Unit projection exceeds cap");
            }
        }
        Check(Loc.T("Optimizer.SlotSummary", true) != "Optimizer.SlotSummary" && Loc.T("Optimizer.SlotSummary", false) != "Optimizer.SlotSummary", "Missing unit slot translation");
    }

    private static void VitalReferences(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        // Independent expected values transcribed from the user's Maximum Stats table.
        var expected = new (string Name, int HP, int? TP)[]
        {
            ("HUmar", 1670, 1181), ("HUnewearl", 1558, 1626),
            ("HUcast", 2012, null), ("HUcaseal", 1630, null),
            ("RAmar", 1770, 1114), ("RAmarl", 1565, 1480),
            ("RAcast", 2214, null), ("RAcaseal", 2140, null),
            ("FOmar", 1425, 2558), ("FOmarl", 1523, 2474),
            ("FOnewm", 1482, 2798), ("FOnewearl", 1398, 3173)
        };
        foreach (var e in expected)
        {
            var reference = CharacterVitalReferences.ForClass(classes, e.Name);
            Check(reference.HP == e.HP && reference.TP == e.TP, "HP/TP reference: " + e.Name);
            bool android = !e.TP.HasValue;
            var p = OptimizerSetup.Manual(e.Name, "Viridia", 1);
            var c = new OptimizerConstraints(new(p, 200), OptimizerMode.Custom,
                new MaterialAllocation(Mind: android ? 0 : 150, HP: 125, TP: android ? 0 : 125),
                false, new string?[] { "", "", "", "" });
            var mag = android ? new OptimizerMag(5, 195, 0, 0) : new OptimizerMag(5, 0, 0, 195);
            var baseline = OptimizerUnits.Project(c, classes, units, mag);
            var equipped = OptimizerUnits.Project(c with { UnitSlots = new string?[] { "010313", "010317", "", "" } }, classes, units, mag);
            var hp = equipped.Single(r => r.Stat == "HP"); var tp = equipped.Single(r => r.Stat == "TP");
            Check(baseline.Single(r => r.Stat == "HP").Effective == e.HP && hp.Effective == e.HP + 80, "HP unit bonus: " + e.Name);
            Check(baseline.Single(r => r.Stat == "TP").Effective == (e.TP ?? 0) && tp.Effective == (android ? 0 : e.TP!.Value + 80), "TP unit bonus: " + e.Name);
            Check(hp.Cap == null && tp.Cap == null && hp.Excess == 0 && tp.Excess == 0, "Vital references must not be hard caps");
            Check(equipped.Count(r => r.Cap > 0) == (android ? 5 : 6), "Vital references altered optimization cap count");
        }
        Console.WriteLine("  20/20 HP/TP reference values matched; direct bonuses remain uncapped");
    }

    private static void LongTerm(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        var p = OptimizerSetup.Manual("HUmar", "Viridia", 1);
        var viewing = new OptimizerRequest(p, 100);
        var longRequest = OptimizerProgression.SearchRequest(viewing, false);
        Check(longRequest.TargetLevel == 200 && OptimizerProgression.SearchRequest(viewing, true) == viewing, "Incorrect search horizon");
        var c = new OptimizerConstraints(longRequest, OptimizerMode.Standard, new(), false, OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var build = OptimizerSearch.Solve(c, classes, units);
        Check(build.Capped == 6, "HUmar long-term standard lost caps");
        var snapshot = OptimizerComparison.Capture(c, build, Array.Empty<string>(), classes);
        var rows100 = OptimizerProgression.ProjectAtLevel(c, build, 100, classes, units);
        var rows200 = OptimizerProgression.ProjectAtLevel(c, build, 200, classes, units);
        Check(rows200.SequenceEqual(build.Rows) && rows100.Single(r => r.Stat == "ATP").Natural < rows200.Single(r => r.Stat == "ATP").Natural, "Level projection incorrect");
        Check(snapshot.Build == build || snapshot.Build.Rows.SequenceEqual(build.Rows), "Snapshot changed");
        Check(OptimizerProgression.RedundantMaterialsAt200(c, build, classes, units) == 0, "Long-term materials redundant");
        var shortC = c with { Request = viewing, Mode = OptimizerMode.MaxStats, UnitSlots = new string?[] { OptimizerMaterials.GodAbility, OptimizerMaterials.GodAbility, OptimizerMaterials.GodAbility, OptimizerMaterials.GodAbility } };
        var materials = new MaterialAllocation(Defense:157, Mind:60, Evade:28, Luck:5, HP:125, TP:125);
        var mag = new OptimizerMag(5,0,120,75);
        var shortRows = OptimizerUnits.Project(shortC with { Additional = materials }, classes, units, mag);
        var shortBuild = new OptimizerBuild(materials, mag, shortC.UnitSlots, shortRows, 4, 6, 1);
        var future = OptimizerProgression.ProjectAtLevel(shortC, shortBuild, 200, classes, units);
        Check(future.Single(r => r.Stat == "DFP").Excess == 242, "Short-term DFP regression");
        Check(OptimizerProgression.RedundantMaterialsAt200(shortC, shortBuild, classes, units) >= 121, "Redundant materials not detected");
        foreach (var name in GameConstants.Classes)
        {
            var existing = OptimizerSetup.Manual(name, "Viridia", 100) with { PowerMaterials = 10 };
            var input = c with { Request = OptimizerProgression.SearchRequest(new(existing, 100), false) };
            var candidate = OptimizerSearch.Solve(input, classes, units);
            Check(OptimizerMaterials.TryBudget(existing, candidate.Additional, out _), "Existing budget violated");
            var earlier = OptimizerProgression.ProjectAtLevel(input, candidate, 100, classes, units);
            Check(earlier.Single(r => r.Stat == "ATP").ConsumedBonus == 20, "Consumed materials changed");
            Check(OptimizerProgression.ProjectAtLevel(input, candidate, 200, classes, units).SequenceEqual(candidate.Rows), "Final preview differs");
            Throws<ArgumentException>(() => OptimizerProgression.ProjectAtLevel(input, candidate, 99, classes, units));
        }
    }

    private static void CharacterTargetBuild(string data, JsonElement catalog)
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"characters.json")));
        var classes=doc.RootElement.GetProperty("classes"); var units=OptimizerUnits.Load(catalog,"en");
        var character=new Character { Name="Target test", ClassName="HUmar", SectionId="Viridia", Level=100, PowerMaterials=10, HpMaterials=15, MagDef=5, MagPow=20 };
        var profile=OptimizerSetup.FromCharacter(character);
        var c=new OptimizerConstraints(new(profile,200),OptimizerMode.Standard,new(),false,OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var build=OptimizerSearch.Solve(c,classes,units,new[]{"ATP"});
        var entry=OptimizerComparison.Capture(c,build,new[]{"ATP"},classes);
        Check(CharacterBuildPlan.TryAttach(character,entry),"Matching build not attached");
        Check(OptimizerComparison.SameRequest(c.Request,new(OptimizerSetup.FromCharacter(character),200)),"Attach changed actual character");
        var restored=JsonSerializer.Deserialize<Character>(JsonSerializer.Serialize(character))!;
        var saved=OptimizerBuildFiles.Deserialize(restored.TargetBuild!,classes,units,data);
        Check(CharacterBuildPlan.MatchesCharacter(restored,saved),"Attached identity lost");
        Check(saved.Build.Additional==build.Additional && saved.Build.Mag==build.Mag && saved.Build.UnitSlots.SequenceEqual(build.UnitSlots),"Attached allocation lost");
        var target=CharacterBuildPlan.TargetMaterials(saved);
        Check(target[0]==10+build.Additional.Power && target[5]==15+build.Additional.HP && target[1]==build.Additional.Mind && target[2]==build.Additional.Defense,"Material total incorrect");
        restored.PowerMaterials++; restored.Level++;
        Check(CharacterBuildPlan.MatchesCharacter(restored,saved) && !CharacterBuildPlan.TryAttach(restored,saved),"Stale source accepted or goal lost after progress");
        var other=new Character { Name=character.Name, ClassName=character.ClassName, SectionId=character.SectionId, Level=character.Level };
        Check(!CharacterBuildPlan.TryAttach(other,saved) && other.TargetBuild==null,"Wrong character accepted");
        Check(JsonSerializer.Deserialize<Character>("{}")!.TargetBuild==null,"Old save incompatible");
    }

    private static void FinalOptimizerIntegration(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        var character = new Character { Name="Integration test", ClassName="HUmar", SectionId="Viridia", Level=100, PowerMaterials=10, MagDef=5, MagPow=20 };
        var profile = OptimizerSetup.FromCharacter(character);
        var c = new OptimizerConstraints(new(profile,200), OptimizerMode.Standard, new(), false, OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var fullMag = new OptimizerMag(5,150,45,0);
        Check(OptimizerMags.CanPlanNew(c,fullMag), "New full Mag route unavailable");
        Check(!OptimizerMags.CanPlanNew(c,OptimizerMags.Saved(profile)), "Partial Mag offered as a new build route");
        Check(!OptimizerMags.CanPlanNew(c,new OptimizerMag(4,151,45,0)), "Invalid Mag route offered");
        Check(!OptimizerMags.CanPlanNew(c with { KeepMag=true },fullMag), "Locked full Mag route offered");
        var locked = c with { KeepMag=true };
        var b = OptimizerSearch.Solve(locked,classes,units);
        var entry = OptimizerComparison.Capture(locked,b,Array.Empty<string>(),classes);
        Check(!OptimizerMags.CanPlanNew(locked,b.Mag) && b.Mag==OptimizerMags.Saved(profile), "Locked allocation not preserved");
        Check(CharacterBuildPlan.TryAttach(character,entry), "Locked goal attachment failed");
        var restored = JsonSerializer.Deserialize<Character>(JsonSerializer.Serialize(character))!;
        var loaded = OptimizerBuildFiles.Deserialize(restored.TargetBuild!,classes,units,data);
        Check(!OptimizerMags.CanPlanNew(loaded.Constraints,loaded.Build.Mag), "Reload offered locked Mag route");
        Check(!CharacterBuildPlan.NeedsReview(restored,loaded), "Fresh goal incorrectly flagged");
        restored.Level++;
        Check(!CharacterBuildPlan.NeedsReview(restored,loaded), "Ordinary level progress incorrectly flagged");
        restored.MagPow++;
        Check(CharacterBuildPlan.NeedsReview(restored,loaded), "Changed locked Mag not flagged");
        restored.MagPow--;
        restored.PowerMaterials = CharacterBuildPlan.TargetMaterials(loaded)[0]+1;
        Check(CharacterBuildPlan.NeedsReview(restored,loaded), "Excess consumed materials not flagged");
        Check(!CharacterBuildPlan.NeedsReview(character,entry), "Original character was modified");
        Check(Loc.T("Optimizer.LockedRouteInfo",true)!=Loc.T("Optimizer.LockedRouteInfo",false), "Missing route translation");
    }

    private static void BuildFiles(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"characters.json")));
        var classes=doc.RootElement.GetProperty("classes"); var units=OptimizerUnits.Load(catalog,"en");
        var p=OptimizerSetup.Manual("HUmar","Viridia",100) with { PowerMaterials=10, Name="Test" };
        var c=new OptimizerConstraints(new(p,200),OptimizerMode.Standard,new(),false,OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var b=OptimizerSearch.Solve(c,classes,units,new[]{"ATP"});
        var e=OptimizerComparison.Capture(c,b,new[]{"ATP"},classes);
        var json=OptimizerBuildFiles.Serialize(e);
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".ppbuild");
        ComparedBuild loaded;
        try { File.WriteAllText(path,json); loaded=OptimizerBuildFiles.Read(path,classes,units); }
        finally { File.Delete(path); }
        Check(OptimizerComparison.SameRequest(e.Constraints.Request,loaded.Constraints.Request),"Saved profile changed");
        Check(loaded.Build.Additional==b.Additional && loaded.Build.Mag==b.Mag && loaded.Build.UnitSlots.SequenceEqual(b.UnitSlots),"Saved allocation changed");
        Check(loaded.Build.Rows.SequenceEqual(b.Rows) && loaded.Budget==e.Budget && loaded.Milestones.SequenceEqual(e.Milestones),"Recomputed projection changed");
        Check(loaded.Priorities.SequenceEqual(e.Priorities),"Saved priorities changed");
        var comparison=new OptimizerComparison(); Check(comparison.Add(loaded)==ComparisonAdd.Added && comparison.Add(e)==ComparisonAdd.Duplicate,"Reload comparison mismatch");
        var report=OptimizerBuildFiles.Report(loaded,classes,units);
        Check(report.Contains("HUmar") && report.Contains("Viridia") && report.Contains("God/Ability") && report.Contains("DEF ") && report.Contains("1670*"),"Incomplete text report");
        var root=System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        root["SchemaVersion"]=99;
        Throws<InvalidDataException>(()=>OptimizerBuildFiles.Deserialize(root.ToJsonString(),classes,units,data));
        root["SchemaVersion"]=1;
        root["Additional"]!["Power"]=251;
        Throws<InvalidDataException>(()=>OptimizerBuildFiles.Deserialize(root.ToJsonString(),classes,units,data));
        root=System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject(); root["UnitSlots"]![0]="";
        Throws<InvalidDataException>(()=>OptimizerBuildFiles.Deserialize(root.ToJsonString(),classes,units,data));
        root=System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        root["Constraints"]!["Request"]!["Profile"]!["UnitIds"]=System.Text.Json.Nodes.JsonNode.Parse("[\"UNKNOWN\"]");
        Throws<InvalidDataException>(()=>OptimizerBuildFiles.Deserialize(root.ToJsonString(),classes,units,data));
        root["Constraints"]!["Request"]!["Profile"]!["UnitIds"]=System.Text.Json.Nodes.JsonNode.Parse("[\"\",\"\",\"\",\"\",\"\"]");
        Throws<InvalidDataException>(()=>OptimizerBuildFiles.Deserialize(root.ToJsonString(),classes,units,data));
        Throws<JsonException>(()=>OptimizerBuildFiles.Deserialize("{",classes,units,data));
        foreach(var key in new[]{"BuildFiles.Save","BuildFiles.Open","BuildFiles.Export","BuildFiles.Invalid"})
            Check(Loc.T(key,true)!=key && Loc.T(key,false)!=key && Loc.T(key,true)!=Loc.T(key,false),"Missing build file translation");
    }

    private static void CompareBuilds(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        var request = new OptimizerRequest(OptimizerSetup.Manual("RAmar", "Viridia", 1), 200);
        var c = new OptimizerConstraints(request, OptimizerMode.Standard, new(), false, OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var a = OptimizerSearch.Solve(c, classes, units);
        var first = OptimizerComparison.Capture(c, a, Array.Empty<string>(), classes);
        var comparison = new OptimizerComparison();
        Check(comparison.Add(first) == ComparisonAdd.Added, "First comparison failed");
        Check(OptimizerMaterials.TryBudget(request.Profile, a.Additional, out var expectedBudget) && first.Budget == expectedBudget, "Comparison reserve changed");
        Check(comparison.Add(first) == ComparisonAdd.Duplicate, "Duplicate build added");
        var other = c with { Request = new(OptimizerSetup.Manual("RAmar", "Viridia", 1), 200), Mode = OptimizerMode.Custom, UnitSlots = new string?[] { "", "", "", "" } };
        var priorities = new[] { "ATP" };
        var b = OptimizerSearch.Solve(other, classes, units, priorities);
        var second = OptimizerComparison.Capture(other, b, priorities, classes);
        priorities[0] = "MST";
        Check(second.Priorities[0] == "ATP", "Priorities were not copied");
        Check(comparison.Add(second) == ComparisonAdd.Added, "Equivalent request rejected");
        Check(comparison.Entries[0].Build.Rows.SequenceEqual(a.Rows), "First build changed");
        Check(OptimizerComparison.SameRequest(request, other.Request), "Equivalent profiles mismatch");
        Check(!OptimizerComparison.SameRequest(request, request with { TargetLevel = 199 }), "Different target accepted");
        Check(!OptimizerComparison.SameRequest(request, request with { Profile = request.Profile with { PowerMaterials = 1 } }), "Different consumed materials accepted");
        Check(comparison.Add(second with { Constraints = other with { Request = request with { TargetLevel = 199 } } }) == ComparisonAdd.DifferentProfile, "Different target added");
        Check(comparison.Add(second with { Priorities = new[] { "DFP" } }) == ComparisonAdd.Added, "Third build rejected");
        Check(comparison.Add(second with { Priorities = new[] { "EVP" } }) == ComparisonAdd.Added, "Fourth build rejected");
        Check(comparison.Add(second with { Priorities = new[] { "ATA" } }) == ComparisonAdd.Full, "Comparison limit ignored");
        comparison.RemoveAt(0); Check(comparison.Entries.Count == 3 && comparison.Entries[0] == second, "Removal changed remaining builds");
        comparison.Clear(); Check(comparison.Entries.Count == 0, "Comparison not cleared");
        foreach (var key in new[] { "Compare.Title", "Compare.Open", "Compare.Add", "Compare.DifferentProfile", "Compare.Scope" })
            Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing comparison translation: " + key);
    }

    private static void CapMilestones(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        var request = new OptimizerRequest(OptimizerSetup.Manual("RAmar", "Viridia", 1), 200);
        var slots = OptimizerMaterials.DefaultSlots(OptimizerMode.Standard);
        var materials = new MaterialAllocation(103, 55, 0, 18, 25, 125, 125);
        var mag = new OptimizerMag(6, 104, 30, 60);
        var c = new OptimizerConstraints(request, OptimizerMode.Standard, materials, false, slots);
        var rows = OptimizerUnits.Project(c, classes, units, mag);
        var build = new OptimizerBuild(materials, mag, slots, rows, 6, 6, 1);
        var milestones = OptimizerProgression.Calculate(request, build, classes);
        Check(milestones.Count == 6, "Incorrect number of capped stats");
        Check(milestones.Single(x => x.Stat == "LCK").WithUnits == 1, "LCK milestone incorrect");
        Check(milestones.Where(x => x.Stat != "LCK").All(x => x.WithUnits == 200), "RAmar milestone incorrect");
        Check(milestones.All(x => x.WithoutUnits == null), "Unequipped milestones incorrect");
        Check(OptimizerMaterials.TryBudget(request.Profile, materials, out var budget) && budget!.CommonRemaining == 49, "Reserve changed");
        var later = OptimizerProgression.Calculate(request with { Profile = request.Profile with { Level = 100 } }, build, classes);
        Check(later.Single(x => x.Stat == "LCK").WithUnits == 100, "Milestone before current level");
    }

    private static void RareTail(JsonElement catalog, JsonElement tables, MagRecipe[] recipes)
    {
        var recipe = recipes.Single(r => r.Id == "v159-techniques-v159-mag63-446-200-u456");
        var owner = new MagPlanner.Character(recipe.Steps[0].ClassIndex, recipe.Steps[0].Section);
        var original = MagRecipeSelection.ReplayExact(recipe, catalog, tables);
        Check(original.Found, "Original Sato recipe invalid");
        int prefix = Array.FindIndex(original.Steps, s => s.State.Form == 63) + 1;
        Check(prefix > 0 && original.Steps.Skip(prefix).Count(s => s.Food == 3) == 769, "Reference tail changed");
        var improved = MagRareTail.Improve(original, owner, catalog, tables, null, 0, CancellationToken.None);
        Check(improved.Found && improved.Steps.Length < original.Steps.Length && improved.Steps.Skip(prefix).All(s => s.Food != 3), "Sato tail was not improved");
        Check(improved.Steps.Take(prefix).SequenceEqual(original.Steps.Take(prefix)), "Evolution prefix changed");
        Check(improved.Steps[^1].State.PB.SequenceEqual(original.Steps[^1].State.PB), "Ordered PB changed");
        Check(improved.Steps[^1].State.Stats.Select(v=>v/100).SequenceEqual(recipe.FinalStats), "Sato stats changed");
        var actual = improved.Steps.Select(step => new MagRecipeStep(step.Food,1,(step.Feeder??owner).ClassIndex,(step.Feeder??owner).Section)).ToArray();
        var replay = MagRecipeValidator.Replay(recipe with { Steps = actual },catalog,tables);
        Check(replay.Found && replay.Steps[^1].State.Stats.SequenceEqual(improved.Steps[^1].State.Stats), "Canonical replay failed");
        Check(replay.Steps[^1].State.IQ == improved.Steps[^1].State.IQ && replay.Steps[^1].State.Synchro == improved.Steps[^1].State.Synchro, "IQ/synchro replay mismatch");
        var restricted = MagRareTail.Improve(original,owner,catalog,tables,new[]{3},0,CancellationToken.None);
        Check(restricted.Steps.Skip(prefix).All(s=>s.Food==3), "Forbidden food introduced");
        var cheap = MagRareTail.Improve(original,owner,catalog,tables,null,1,CancellationToken.None);
        Check(MagRouteAnalysis.Summarize(cheap,owner).BaseCost <= MagRouteAnalysis.Summarize(original,owner).BaseCost, "Economy mode cost increased");
        using var cts = new CancellationTokenSource(); cts.Cancel();
        Throws<OperationCanceledException>(() => MagRareTail.Improve(original,owner,catalog,tables,null,0,cts.Token));
        Console.WriteLine($"  Sato rare tail: {original.Steps.Length-prefix} -> {improved.Steps.Length-prefix} feeds, 0 Monofluids");
    }

    private static void PremiumTail(JsonElement catalog, JsonElement tables, MagRecipe[] recipes)
    {
        var seed = recipes.Single(r=>r.Id=="sato-physical-100-u0");
        var head=MagRecipeSelection.ReplayExact(seed,catalog,tables);
        Check(head.Found && head.Steps[^1].State.Level==100,"Sato seed failed");
        var owner=new MagPlanner.Character(seed.Steps[0].ClassIndex,seed.Steps[0].Section);
        var feeder=head.Steps[^1].Feeder??owner;
        var state=head.Steps[^1].State.Copy(); var steps=head.Steps.ToList();
        int Param(int form,string key)=>catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        while(state.Level<200 && steps.Count<3000)
        {
            state.Feed(tables[Param(state.Form,"FeedTable")][2],feeder.ClassIndex/4,feeder.Section,feeder.ClassIndex%2==1,f=>Param(f,"PhotonBlast"));
            steps.Add(new(2,state.Copy(),feeder));
        }
        Check(state.Level==200 && steps.Count-head.Steps.Length==458 && state.Stats.Select(v=>v/100).SequenceEqual(new[]{18,137,45,0}),"Premium baseline changed");
        var original=new MagPlanner.Result(true,steps.ToArray(),steps.Count);
        var improved=MagRareTail.Improve(original,owner,catalog,tables,null,0,CancellationToken.None);
        Check(improved.Steps.Take(head.Steps.Length).SequenceEqual(head.Steps),"Prefix changed");
        Check(improved.Steps.Skip(head.Steps.Length).All(s=>s.Food!=2),"Expensive Trimates retained");
        Check(improved.Steps[^1].State.Stats.Select(v=>v/100).SequenceEqual(new[]{18,137,45,0}) && improved.Steps[^1].State.Form==63 && improved.Steps[^1].State.PB.SequenceEqual(state.PB),"Goal changed");
        Check(MagRareTail.Score(improved.Steps)<MagRareTail.Score(original.Steps) && MagRouteAnalysis.Summarize(improved,owner).BaseCost<MagRouteAnalysis.Summarize(original,owner).BaseCost,"No practical improvement");
        var restricted=MagRareTail.Improve(original,owner,catalog,tables,new[]{2},0,CancellationToken.None);
        Check(restricted.Steps.Skip(head.Steps.Length).All(s=>s.Food==2),"Restricted premium route changed");
        Console.WriteLine($"  Trimate tail: 458 -> {improved.Steps.Length-head.Steps.Length} feeds; 0 Trimates in replacement");
    }

    private static void LowDefFreeRoute(JsonElement catalog, JsonElement tables)
    {
        int[] goal = { 5, 32, 18, 145 };
        var owner = new MagPlanner.Character(9, 9);
        var route = MagFreePlanner.DiversifiedFeeds(catalog, tables, goal, Array.Empty<int>(), owner, null, CancellationToken.None);
        Check(route.Found && route.Steps.Length > 0, "Diversified search did not find FOmarl goal");
        int Param(int form, string name) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(name).GetInt32();
        var state = new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
        foreach (var step in route.Steps)
        {
            Check(step.Feeder == owner, "Unexpected transfer");
            state.Feed(tables[Param(state.Form, "FeedTable")][step.Food], 2, 9, true, f => Param(f, "PhotonBlast"));
            Check(state.Form == step.State.Form && state.Stats.SequenceEqual(step.State.Stats) && state.PB.SequenceEqual(step.State.PB), "Replay mismatch");
        }
        Check(state.Level == 200 && state.Stats.Select(x => x / 100).SequenceEqual(goal), "Incorrect final stats");
        var (result, feeder) = MagFreePlanner.Find(catalog, tables, goal, Array.Empty<int>(), owner, null, 0, CancellationToken.None);
        Check(result.Found && feeder == owner && result.Steps.All(s => s.Feeder == owner) && result.Steps[^1].State.Stats.Select(x => x / 100).SequenceEqual(goal), "Public search failed exact goal");
        var forbidden = MagFreePlanner.DiversifiedFeeds(catalog, tables, goal, Array.Empty<int>(), owner, Array.Empty<int>(), CancellationToken.None);
        Check(!forbidden.Found, "Disallowed foods used");
        using var cts = new CancellationTokenSource(); cts.Cancel();
        Throws<OperationCanceledException>(() => MagFreePlanner.DiversifiedFeeds(catalog, tables, goal, Array.Empty<int>(), owner, null, cts.Token));
        // User-reported route: a few expensive items must trigger the same
        // practical alternative search as a long premium-food run.
        var baselineState = new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
        var baselineSteps = new List<MagPlanner.Step>();
        foreach (var run in new[] { (0,13), (10,2), (7,128), (5,1), (3,3), (1,76), (3,56), (9,1), (4,849), (1,135) })
        for (int i = 0; i < run.Item2; i++)
        {
            baselineState.Feed(tables[Param(baselineState.Form,"FeedTable")][run.Item1],2,9,true,f=>Param(f,"PhotonBlast"));
            baselineSteps.Add(new(run.Item1,baselineState.Copy(),owner));
        }
        Check(baselineSteps.Count == 1264 && baselineState.Level == 200 && baselineState.Stats.Select(x=>x/100).SequenceEqual(goal), "FOmarl reference route changed");
        Check(baselineSteps.Count(x=>MagRareTail.Premium(x.Food))==3 && MagRareTail.Problematic(baselineSteps.ToArray()), "Small premium-food use did not trigger improvement");
        var restrictedFoods = Enumerable.Range(0,GameConstants.FoodIds.Length).Where(f=>!MagRareTail.Premium(f)).ToArray();
        var alternative = MagFreePlanner.DiversifiedFeeds(catalog,tables,goal,Array.Empty<int>(),owner,restrictedFoods,CancellationToken.None);
        Check(alternative.Found && alternative.Steps.All(s=>restrictedFoods.Contains(s.Food)&&s.Feeder==owner),"No valid common-food FOmarl alternative");
        Check(alternative.Steps[^1].State.Stats.Select(x=>x/100).SequenceEqual(goal) && MagRareTail.Score(alternative.Steps)<MagRareTail.Score(baselineSteps),"Common-food route is not a practical improvement");
        var improved = MagRareTail.ImproveFree(new MagPlanner.Result(true,baselineSteps.ToArray(),baselineSteps.Count),owner,catalog,tables,goal,Array.Empty<int>(),null,0,CancellationToken.None);
        Check(improved.Found && improved.Steps.All(s=>(s.Feeder??owner)==owner) && improved.Steps[^1].State.Stats.Select(x=>x/100).SequenceEqual(goal),"Improved FOmarl route changed goal or owner");
        Check(MagRareTail.Score(improved.Steps)<MagRareTail.Score(baselineSteps),"Public practical improvement did not improve the reported route");
        Console.WriteLine($"  FOmarl route: {result.Steps.Length} feeds, exact 5/32/18/145; common-food alternative: {alternative.Steps.Length} feeds, 0 premium foods");
    }

    private static void LongFreeRoute(JsonElement catalog, JsonElement tables)
    {
        int[] goal = { 6, 104, 30, 60 };
        var owner = new MagPlanner.Character(4, 0);
        // Independent replay of the exact 1,528-feed candidate found during development.
        var state = new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
        int Param(int form, string name) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(name).GetInt32();
        foreach (var run in new[] { (7,163), (8,89), (1,831), (4,445) })
            for (int k = 0; k < run.Item2; k++)
                state.Feed(tables[Param(state.Form, "FeedTable")][run.Item1], 1, 0, false, f => Param(f, "PhotonBlast"));
        Check(state.Level == 200 && state.Stats.Select(x => x / 100).SequenceEqual(goal), "Alternative route replay failed");
        var (result, feeder) = MagFreePlanner.Find(catalog, tables, goal, Array.Empty<int>(), owner, null, 0, CancellationToken.None);
        Check(result.Found && result.Steps.Length <= 1850, "Long route not found or regressed");
        Check(feeder == owner && result.Steps.All(s => s.Feeder == owner), "Unexpected feeder change");
        Check(result.Steps[^1].State.Stats.Select(x => x / 100).SequenceEqual(goal), "Search returned incorrect final stats");
        Console.WriteLine($"  RAmar route: {result.Steps.Length} feeds, {result.Steps.Count(s => s.Food == 3)} Monofluids");
    }

    private static void SatoTransferRegression(JsonElement catalog, JsonElement tables, MagRecipe[] recipes)
    {
        var owner = new MagPlanner.Character(0, 0); // HUmar / Viridia
        int[] goal = { 5, 150, 45, 0 };
        int target = 63; // Sato
        var recipe = recipes.Single(r => r.Id == "sato-physical-200-u1");
        Check(recipe.TargetForm == target && recipe.FinalStats.SequenceEqual(goal), "Sato reference changed");
        // Exercise the new per-feed JSON lookups even when the primary replay cannot finish.
        var probe = new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
        var feeder = MagLateTransfer.Feed(probe, 6, target, owner, true, catalog, tables);
        Check(feeder == owner, "Unexpected feeder for level 5");
        var replay = MagLateTransfer.Replay(recipe, catalog, tables, owner, true, Array.Empty<int>(), CancellationToken.None);
        Check(replay.Examined > 0, "Primary replay did not start");
        var (result, firstOwner) = MagLateTransfer.Find(catalog, tables, target, goal, Array.Empty<int>(), owner, true, null, 0, CancellationToken.None);
        Check(result.Found && result.Steps.Length > 0, "Sato goal not found, including verified fallback");
        var last = result.Steps[^1].State;
        Check(last.Form == target && last.Level == 200 && last.Stats.Select(v => v / 100).SequenceEqual(goal), "Incorrect Sato outcome");
        var actual = result.Steps.Select(step => new MagRecipeStep(step.Food, 1, (step.Feeder ?? firstOwner).ClassIndex, (step.Feeder ?? firstOwner).Section)).ToArray();
        var canonical = MagRecipeValidator.Replay(recipe with { Steps = actual, PhotonBlasts = last.PB }, catalog, tables);
        Check(canonical.Found && canonical.Steps[^1].State.Stats.SequenceEqual(last.Stats), "Sato canonical replay mismatch");
        Console.WriteLine(MagLateTransfer.UsesPrimary(result, owner, target) ? "  Sato: primary owner / late transfer" : "  Sato: verified fallback route");
    }

    private static void LateRareTransfer(JsonElement catalog, JsonElement tables, MagRecipe[] recipes)
    {
        var owner=new MagPlanner.Character(4,0); // RAmar / Viridia
        var recipe=recipes.Single(r=>r.Id=="diwari-physical-200-solo-u83");
        var result=MagLateTransfer.Replay(recipe,catalog,tables,owner,true,Array.Empty<int>(),CancellationToken.None);
        Check(result.Found && MagLateTransfer.UsesPrimary(result,owner,recipe.TargetForm),"Late transfer route not found");
        var foreign=result.Steps.Select((s,i)=>(s,i)).Where(x=>x.s.Feeder!=owner).ToArray();
        Check(foreign.Length==1 && result.Steps[foreign[0].i-1].State.Level==99 && foreign[0].s.State.Level==100,"Secondary feeder not confined to evolution");
        Check(result.Steps[^1].State.Form==recipe.TargetForm && result.Steps[^1].State.Stats.Select(v=>v/100).SequenceEqual(recipe.FinalStats),"Wrong final rare build");
        // Replay the actual per-feed owner sequence through the canonical validator.
        var actual=result.Steps.Select(s=>new MagRecipeStep(s.Food,1,(s.Feeder??owner).ClassIndex,(s.Feeder??owner).Section)).ToArray();
        var replay=MagRecipeValidator.Replay(recipe with { Steps=actual, PhotonBlasts=result.Steps[^1].State.PB },catalog,tables);
        Check(replay.Found && replay.Steps[^1].State.Stats.SequenceEqual(result.Steps[^1].State.Stats),"Canonical replay mismatch");
        Check(!MagLateTransfer.Replay(recipe,catalog,tables,owner,false,Array.Empty<int>(),CancellationToken.None).Found,"Forbidden transfer accepted");
        var planned=MagLateTransfer.Find(catalog,tables,recipe.TargetForm,recipe.FinalStats,Array.Empty<int>(),owner,true,null,0,CancellationToken.None);
        Check(planned.Item2==owner && MagLateTransfer.UsesPrimary(planned.Item1,owner,recipe.TargetForm),"Planner did not prioritize the primary owner");
        var original=new MagPlanner.Character(recipe.Steps[0].ClassIndex,recipe.Steps[0].Section);
        var solo=MagLateTransfer.Replay(recipe,catalog,tables,original,false,Array.Empty<int>(),CancellationToken.None);
        Check(solo.Found && solo.Steps.All(s=>s.Feeder==original),"Compatible owner should need no transfer");
        using var cancel=new CancellationTokenSource();cancel.Cancel();
        Throws<OperationCanceledException>(()=>MagLateTransfer.Find(catalog,tables,recipe.TargetForm,recipe.FinalStats,Array.Empty<int>(),owner,true,null,0,cancel.Token));
    }

    private static void RareOptimizer(string data, JsonElement catalog, JsonElement tables, MagRecipe[] recipes)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        var p = OptimizerSetup.Manual("HUmar", "Viridia", 1);
        var c = new OptimizerConstraints(new(p, 200), OptimizerMode.Standard, new(), false,
            OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        for (int form = GameConstants.FirstRareForm; form <= GameConstants.LastRareForm; form++)
        {
            var input = c with { RequiredMagForm = form };
            var build = OptimizerSearch.Solve(input, classes, units, dataPath: data);
            var goal = new[] { build.Mag.Def, build.Mag.Pow, build.Mag.Dex, build.Mag.Mind };
            Check(build.RequiredMagForm == form && goal.Sum() == 200, "Rare form constraint lost");
            Check(build.UnitSlots.SequenceEqual(input.UnitSlots), "Fixed units changed");
            Check(OptimizerMaterials.TryBudget(p, build.Additional, out _), "Rare build exceeded material budget");
            Check(recipes.Any(r => r.TargetForm == form && r.FinalStats.SequenceEqual(goal) &&
                MagRecipeSelection.ReplayExact(r, catalog, tables).Found), "Rare build has no replayable route");
            Check(OptimizerUnits.Project(input with { Additional = build.Additional, UnitSlots = build.UnitSlots }, classes, units, build.Mag).SequenceEqual(build.Rows), "Rare projection inconsistent");
        }
        var auto = c with { RequiredMagForm = 63, Mode = OptimizerMode.MaxStats, UnitSlots = new string?[] { null, null, OptimizerMaterials.GodBattle, "" } };
        var automatic = OptimizerSearch.Solve(auto, classes, units, dataPath: data);
        Check(automatic.RequiredMagForm == 63 && automatic.UnitSlots[2] == OptimizerMaterials.GodBattle && automatic.UnitSlots[3] == "" && automatic.UnitSlots.All(id => id != null), "Rare automatic slots invalid");
        Check(OptimizerMaterials.TryBudget(p, automatic.Additional, out _), "Rare automatic search exceeded budget");
        var android = c with { Request = new(OptimizerSetup.Manual("HUcast", "Viridia", 1), 200), RequiredMagForm = 63 };
        Check(OptimizerSearch.Solve(android, classes, units, dataPath: data).Mag.Mind == 0, "Rare Android Mag has MIND");
        var spent = c with { Request = new(p with { PowerMaterials = 250 }, 200), RequiredMagForm = 63 };
        var result = OptimizerSearch.Solve(spent, classes, units, dataPath: data);
        Check(result.Additional.Power + result.Additional.Defense + result.Additional.Mind + result.Additional.Evade + result.Additional.Luck == 0, "Rare search reused materials");
        Throws<ArgumentException>(() => OptimizerSearch.Solve(c with { Request = new(p with { MagDef = 5, MagPow = 150, MagDex = 45 }, 200), KeepMag = true, RequiredMagForm = 63 }, classes, units, dataPath: data));
        Throws<ArgumentException>(() => OptimizerSearch.Solve(c with { RequiredMagForm = 99 }, classes, units, dataPath: data));
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        Throws<OperationCanceledException>(() => OptimizerSearch.Solve(c with { RequiredMagForm = 63 }, classes, units, token: cancellation.Token, dataPath: data));
    }

    private static void SearchRefinement(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        // Independent exhaustive enumeration with five remaining common materials.
        // Same ranking as the solver, using the public projection rather than its raw math.
        foreach (var name in new[] { "HUmar", "FOnewm", "HUcast" })
        {
            bool android = MaterialInference.IsAndroid(name);
            var p = OptimizerSetup.Manual(name, "Viridia", 1) with
            {
                PowerMaterials = MaterialInference.CommonLimit(name) - 5,
                MagDef = 5, MagPow = android ? 149 : 100, MagDex = 46, MagMind = android ? 0 : 49
            };
            var c = new OptimizerConstraints(new(p, 200), OptimizerMode.Standard, new(), true,
                OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
            foreach (var priority in new[] { Array.Empty<string>(), new[] { "DFP", "EVP" } })
            {
                (int, double, int, double, double, int) Rank(IReadOnlyList<UnitProjection> rows, MaterialAllocation a)
                {
                    var capped = rows.Where(r => r.Cap > 0).ToArray();
                    var important = capped.Where(r => priority.Contains(r.Stat)).ToArray();
                    return (important.Count(r => r.Effective >= r.Cap!.Value),
                        Math.Round(important.Sum(r => r.Effective / r.Cap!.Value), 10),
                        capped.Count(r => r.Effective >= r.Cap!.Value),
                        Math.Round(capped.Sum(r => r.Effective / r.Cap!.Value), 10),
                        -capped.Sum(r => r.Excess), -(a.Power+a.Defense+a.Mind+a.Evade+a.Luck));
                }
                var actual = OptimizerSearch.Solve(c, classes, units, priority);
                var score = Rank(actual.Rows, actual.Additional);
                int examined = 0;
                for (int power=0; power<=5; power++)
                for (int defense=0; defense<=5-power; defense++)
                for (int mind=0; mind<=(android ? 0 : 5-power-defense); mind++)
                for (int evade=0; evade<=5-power-defense-mind; evade++)
                for (int luck=0; luck<=5-power-defense-mind-evade; luck++)
                {
                    var a = new MaterialAllocation(power, defense, mind, evade, luck, 125, android ? 0 : 125);
                    var rows = OptimizerUnits.Project(c with { Additional = a }, classes, units, actual.Mag);
                    Check(score.CompareTo(Rank(rows,a)) >= 0, "Fixed-Mag allocation beaten by exhaustive enumeration: " + name);
                    examined++;
                }
                Check(examined > 100 && actual.CandidatesChecked <= 64, "Fixed-Mag search did not use subset enumeration");
                Check(actual.Mag == OptimizerMags.Saved(p) && actual.UnitSlots.SequenceEqual(c.UnitSlots), "Refinement changed fixed resources");
            }
        }
        // A weaker Arm unit reaches ATA cap with less waste than the strongest Arm unit.
        var profile = OptimizerSetup.Manual("HUmar", "Viridia", 200) with
        { PowerMaterials = 250, MagDef = 5, MagPow = 150, MagDex = 44, MagMind = 1 };
        var armOnly = units.Where(x => x.Key is "010309" or "01030B").ToDictionary(x => x.Key, x => x.Value);
        var automatic = new OptimizerConstraints(new(profile, 200), OptimizerMode.Custom, new(), true,
            new string?[] { null, "", "", "" });
        var weaker = OptimizerSearch.Solve(automatic, classes, armOnly, new[] { "ATA" });
        Check(weaker.UnitSlots[0] == "010309", "Refinement missed General/Arm over God/Arm");
        Check(weaker.Rows.Single(r=>r.Stat=="ATA").Excess == 1, "Weaker unit waste incorrect");
        Check(weaker.Additional.Power + weaker.Additional.Defense + weaker.Additional.Mind + weaker.Additional.Evade + weaker.Additional.Luck == 0, "Refinement reused spent materials");
        var standard = new OptimizerConstraints(new(OptimizerSetup.Manual("HUmar", "Viridia", 1), 200),
            OptimizerMode.Standard, new(), false, OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        var final = OptimizerSearch.Solve(standard, classes, units);
        Check(final.Capped == 6 && final.Rows.Where(r=>r.Cap > 0).All(r=>r.Excess == 0), "Known Standard build regressed");
        Check(OptimizerMaterials.TryBudget(standard.Request.Profile, final.Additional, out var budget) && budget!.CommonRemaining >= 47, "Known Standard reserve regressed");
        Console.WriteLine("  Fixed-Mag material allocation compared against exhaustive small budgets; weaker unit refinement checked");
    }

    private static void OptimizerAutomatic(string data, JsonElement catalog)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "characters.json")));
        var classes = doc.RootElement.GetProperty("classes");
        var units = OptimizerUnits.Load(catalog, "en");
        var p = OptimizerSetup.Manual("HUmar", "Viridia", 1);
        var c = new OptimizerConstraints(new(p, 200), OptimizerMode.Standard, new(), false,
            OptimizerMaterials.DefaultSlots(OptimizerMode.Standard));
        void Verify(OptimizerConstraints input, OptimizerBuild build)
        {
            Check(OptimizerMaterials.TryBudget(input.Request.Profile, build.Additional, out var remaining) && remaining != null, "Search exceeded material budget");
            Check(OptimizerMags.IsValid(build.Mag), "Search produced invalid Mag");
            Check(input.KeepMag ? build.Mag == OptimizerMags.Saved(input.Request.Profile) : OptimizerMags.Level(build.Mag) == 200, "Mag constraint changed");
            Check(build.UnitSlots.Count == 4 && build.UnitSlots.All(id => id != null && (id == "" || units.ContainsKey(id))), "Unresolved unit slot");
            for(int i=0;i<4;i++) if(input.UnitSlots[i] != null) Check(input.UnitSlots[i] == build.UnitSlots[i], "Fixed or reserved slot changed");
            var projection = OptimizerUnits.Project(input with { Additional = build.Additional, UnitSlots = build.UnitSlots }, classes, units, build.Mag);
            Check(projection.SequenceEqual(build.Rows), "Build projection inconsistent");
            Check(build.Capped == build.Rows.Count(r => r.Cap > 0 && r.Effective >= r.Cap.Value) && build.CandidatesChecked > 0, "Invalid search summary");
            Check(remaining!.HpRemaining == 0 && remaining.TpRemaining == 0, "Independent material budget not filled");
        }
        var standard = OptimizerSearch.Solve(c, classes, units);
        Verify(c, standard);
        Check(standard.Capped == 6, "Known HUmar Standard build should reach six caps");
        var again = OptimizerSearch.Solve(c, classes, units);
        Check(standard.Additional == again.Additional && standard.Mag == again.Mag && standard.UnitSlots.SequenceEqual(again.UnitSlots), "Search not deterministic");
        var locked = c with { Request = new(p with { PowerMaterials = 250, MagDef = 5, MagPow = 150, MagDex = 45 }, 200), KeepMag = true };
        var retained = OptimizerSearch.Solve(locked, classes, units);
        Verify(locked, retained);
        Check(retained.Additional.Power + retained.Additional.Defense + retained.Additional.Mind + retained.Additional.Evade + retained.Additional.Luck == 0, "Consumed material budget reused");
        Check(retained.Rows.Single(r => r.Stat == "ATP").Excess == 386, "Wasted ATP disappeared");
        var auto = c with { Mode = OptimizerMode.MaxStats, UnitSlots = new string?[] { null, null, OptimizerMaterials.GodBattle, "" } };
        var automated = OptimizerSearch.Solve(auto, classes, units);
        Verify(auto, automated);
        Check(automated.Capped == 6, "Automatic choices should match feasible Standard build");
        foreach (var name in GameConstants.Classes)
        {
            var sample = c with { Request = new(OptimizerSetup.Manual(name, "Viridia", 1), 200) };
            var build = OptimizerSearch.Solve(sample, classes, units, new[] { "ATA", "ATP" });
            Verify(sample, build);
            if (MaterialInference.IsAndroid(name)) Check(build.Additional.Mind == 0 && build.Additional.TP == 0 && build.Mag.Mind == 0, "Android allocated unusable stats");
        }
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        Throws<OperationCanceledException>(() => OptimizerSearch.Solve(c, classes, units, token: cancellation.Token));
        Throws<ArgumentException>(() => OptimizerSearch.Solve(c with { UnitSlots = new string?[] { "missing", "", "", "" } }, classes, units));
        Console.WriteLine("  Automatic builds checked for all 12 classes, fixed slots and locked resources");
    }

    private static void OptimizerInputs()
    {
        foreach (string className in GameConstants.Classes)
        {
            var manual = OptimizerSetup.Manual(className, "Viridia", 1);
            Check(OptimizerSetup.Validate(new(manual, 200)) == OptimizerInputError.None, "Valid manual profile rejected");
            Check(manual.CharacterId == null && manual.MagPow == 0 && manual.UnitIds.All(string.IsNullOrEmpty), "Manual defaults changed");
        }
        var saved = new Character { Name = "Test", ClassName = "RAmar", SectionId = "Yellowboze", Level = 124,
            PowerMaterials = 87, DefenseMaterials = 56, MindMaterials = 48, EvadeMaterials = 34, LuckMaterials = 25,
            HpMaterials = 2, TpMaterials = 3, MagDef = 5, MagPow = 120, MagDex = 60, MagMind = 15,
            UnitIds = new[] { "unit1", "unit2", "", "" } };
        var snapshot = OptimizerSetup.FromCharacter(saved);
        saved.UnitIds[0] = "changed"; saved.Level = 1; saved.PowerMaterials = 0;
        Check(snapshot.CharacterId == saved.Id && snapshot.Level == 124 && snapshot.PowerMaterials == 87 &&
            snapshot.DefenseMaterials == 56 && snapshot.MindMaterials == 48 && snapshot.EvadeMaterials == 34 &&
            snapshot.LuckMaterials == 25 && snapshot.HpMaterials == 2 && snapshot.TpMaterials == 3 &&
            snapshot.MagDef == 5 && snapshot.MagPow == 120 && snapshot.MagDex == 60 && snapshot.MagMind == 15 &&
            snapshot.UnitIds.SequenceEqual(new[] { "unit1", "unit2", "", "" }), "Snapshot changed or lost values");
        Check(OptimizerSetup.Validate(new(snapshot, 124)) == OptimizerInputError.None, "Same-level target rejected");
        Check(OptimizerSetup.Validate(new(snapshot, 123)) == OptimizerInputError.TargetBelowCurrent, "Lower target accepted");
        Check(OptimizerSetup.Validate(new(snapshot, 201)) == OptimizerInputError.InvalidTargetLevel, "Target 201 accepted");
        Check(OptimizerSetup.Validate(new(snapshot, 0)) == OptimizerInputError.InvalidTargetLevel, "Target 0 accepted");
        Check(OptimizerSetup.Validate(new(snapshot with { Level = 0 }, 200)) == OptimizerInputError.InvalidCurrentLevel, "Current 0 accepted");
        Check(OptimizerSetup.Validate(new(snapshot with { Level = 201 }, 200)) == OptimizerInputError.InvalidCurrentLevel, "Current 201 accepted");
        Check(OptimizerSetup.Validate(new(snapshot with { ClassName = "invalid" }, 200)) == OptimizerInputError.UnknownClass, "Unknown class accepted");
        Check(OptimizerSetup.Validate(new(snapshot with { SectionId = "invalid" }, 200)) == OptimizerInputError.UnknownSection, "Unknown section accepted");
        foreach (var error in Enum.GetValues<OptimizerInputError>().Where(x => x != OptimizerInputError.None))
        {
            string key = "Optimizer.Error." + error;
            Check(Loc.T(key, true) != key && Loc.T(key, false) != key, "Missing optimizer translation: " + key);
        }
    }

    private static void Run(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("PASS: " + name); }
        catch (Exception ex) { failures++; Console.Error.WriteLine($"FAIL: {name}: {ex}"); }
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }
    private static MagSimulator Fresh() => new() { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
    private static void Constants(JsonElement catalog, JsonElement tables)
    {
        Check(GameConstants.Classes.SequenceEqual(new[] { "HUmar", "HUnewearl", "HUcast", "HUcaseal", "RAmar", "RAmarl", "RAcast", "RAcaseal", "FOmar", "FOmarl", "FOnewm", "FOnewearl" }), "Class order changed");
        Check(GameConstants.Sections.SequenceEqual(new[] { "Viridia", "Greennill", "Skyly", "Bluefull", "Purplenum", "Pinkal", "Redria", "Oran", "Yellowboze", "Whitill" }), "Section order changed");
        Check(GameConstants.PhotonBlastNames.SequenceEqual(new[] { "Farlla", "Estlla", "Golla", "Pilla", "Leilla", "Mylla & Youlla" }), "PB order changed");
        Check(GameConstants.FoodIds.SequenceEqual(new[] { "030000", "030001", "030002", "030100", "030101", "030102", "030600", "030601", "030300", "030400", "030500" }), "Food order changed");
        Check(MagPlanner.Prices.SequenceEqual(new[] { 50, 300, 2000, 100, 500, 3600, 60, 60, 300, 500, 5000 }), "Prices changed");
        Check(GameConstants.StatKeys.SequenceEqual(new[] { "DEF", "POW", "DEX", "MIND" }), "Stat order changed");
        Check(tables.GetArrayLength() == 8, "Feeding table count changed");
        foreach (var id in GameConstants.FoodIds) Check(catalog.TryGetProperty(id, out _), "Missing food: " + id);
        foreach (var table in tables.EnumerateArray())
        {
            Check(table.GetArrayLength() == 11, "Unexpected food count");
            foreach (var food in table.EnumerateArray())
                foreach (var key in GameConstants.FeedingKeys) _ = food.GetProperty(key).GetInt32();
        }
        Check(GameConstants.EvolutionMilestones.SequenceEqual(new[] { 10, 35, 50, 100 }), "Milestones changed");
    }
    private static void Simulator(JsonElement tables)
    {
        var s = Fresh(); var copy = s.Copy();
        Check(s.Level == 5 && s.Synchro == 20 && s.Form == 0 && s.IQ == 0 && s.PB.Length == 0, "Initial state changed");
        s.Feed(tables[0][0], 0, 0, false, _ => 255);
        Check(s.Stats.SequenceEqual(new[] { 505, 40, 5, 0 }) && s.IQ == 3 && s.Synchro == 23, "First Monomate changed");
        Check(copy.Stats.SequenceEqual(new[] { 500, 0, 0, 0 }), "Copy mutated");
        using var food = JsonDocument.Parse("{\"DEF\":0,\"POW\":40,\"DEX\":0,\"MIND\":0,\"IQ\":50,\"Synchro\":50}");
        var max = new MagSimulator { Form = 63, Stats = new[] { 500, 19590, 0, 0 }, IQ = 190, Synchro = 110, PB = new[] { 4, 3, 0 } };
        max.Feed(food.RootElement, 0, 0, false, _ => 1);
        Check(max.Level == 200 && max.Stats[1] == 19599 && max.IQ == 200 && max.Synchro == 120 && max.Form == 63 && max.PB.SequenceEqual(new[] { 4, 3, 0 }), "Max level / limits changed");
    }
    private static void CellEvolution(JsonElement catalog, JsonElement tables)
    {
        MagSimulator State(int form, int def, int pow, int dex, int mind, int iq = 200, int sync = 120) => new()
        { Form=form, Stats=new[]{def*100+12,pow*100,dex*100,mind*100}, IQ=iq, Synchro=sync, PB=new[]{0,3,4} };
        MagCells.Rule Rule(int target) => MagCells.Rules.Single(r=>r.Target==target);
        void Apply(MagSimulator state,int target,int owner=1,int section=0,int? expected=null)
        {
            var before=state.Copy();
            Check(MagCells.TryApply(state,Rule(target),section,owner),$"Cell refused: {target}");
            Check(state.Form==(expected??target) && state.Stats.SequenceEqual(before.Stats) && state.PB.SequenceEqual(before.PB) && state.IQ==before.IQ && state.Synchro==before.Synchro,"Cell changed gauges or PB");
        }
        void Reject(MagSimulator state,int target,int owner=1,int section=0)
        {
            var before=state.Copy();
            Check(!MagCells.TryApply(state,Rule(target),section,owner) && state.Form==before.Form && state.Stats.SequenceEqual(before.Stats),"Invalid cell accepted");
        }
        foreach(var r in MagCells.Rules)
        {
            Check(catalog.TryGetProperty(r.ItemId,out _) && catalog.TryGetProperty($"02{r.Target:X2}",out _),"Cell catalog ID missing");
            Check(MagCells.IsCellForm(r.Target),"Cell target not permanent");
        }
        Check(MagCells.Rules.Count==18 && MagCells.Rules.Select(r=>r.ItemId).Distinct().Count()==17,"Cell catalog count");
        for(int section=0;section<10;section++)
        {
            Apply(State(5,5,95,0,0),33,section:section,expected:section%2==0?33:29);
            Apply(State(5,5,95,0,0),39,section:section,expected:section%2==0?39:34);
        }
        Reject(State(5,5,94,0,0),33); Reject(State(63,5,95,0,0),33); Reject(State(29,5,95,0,0),39);
        Apply(State(5,5,70,70,0),40); Reject(State(5,5,70,69,0),40);
        Apply(State(5,5,95,0,0),41);
        Apply(State(5,5,115,0,0,180,110),42);
        Reject(State(5,5,114,0,0),42); Reject(State(5,5,115,0,0,179,110),42); Reject(State(5,5,115,0,0,180,109),42);
        Apply(State(5,35,35,35,35),43); Reject(State(5,34,35,35,35),43);
        Apply(State(5,5,45,0,0),44); Apply(State(5,5,45,0,0),45);
        Apply(State(5,5,95,0,0),46); var devil=State(5,5,95,0,0); Apply(devil,47); Apply(devil,56);
        Reject(State(4,5,95,0,0),46); Reject(State(5,5,95,0,0),56);
        var system=State(0,5,0,0,0); Reject(system,49,59); Apply(system,49,60);
        system.Stats[1]=5500; Reject(system,50,69); Apply(system,50,70);
        system.Stats[1]=6500; Apply(system,51,80); system.Stats[1]=8500; Apply(system,52,90); system.Stats[1]=9500; Apply(system,53,100);
        Apply(State(10,5,45,0,0),54); Reject(State(5,5,45,0,0),54);
        Apply(State(28,5,45,0,0),55); Reject(State(5,5,45,0,0),55);
        using var neutral=JsonDocument.Parse("{\"DEF\":0,\"POW\":0,\"DEX\":0,\"MIND\":0,\"IQ\":0,\"Synchro\":0}");
        foreach(int form in MagCells.Rules.SelectMany(r=>r.OddTarget<0?new[]{r.Target}:new[]{r.Target,r.OddTarget}).Distinct())
        {
            var mag=State(form,5,50,45,0);
            for(int cls=0;cls<3;cls++)for(int section=0;section<10;section++)
            { mag.Feed(neutral.RootElement,cls,section,true,_=>1); Check(mag.Form==form && mag.PB.SequenceEqual(new[]{0,3,4}),"Cell form changed during feeding"); }
        }
        var original=State(5,5,95,0,0);var evolved=original.Copy();Apply(evolved,33);
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            MagSaveService.Write(path,new SavedMag{State=evolved,Undo=new[]{original},History=new[]{"1. Cell of MAG 502 — Lv 100"},BatchSizes=new[]{1},BatchNames=new[]{"Cell of MAG 502"},ClassIndex=0,SectionIndex=0,Exact=true});
            var loaded=MagSaveService.Read(path,catalog,"Invalid save");
            Check(loaded.State.Form==33 && loaded.Undo[0].Form==5 && loaded.State.Stats.SequenceEqual(loaded.Undo[0].Stats),"Cell save / undo mismatch");
        }
        finally { File.Delete(path); }
        Console.WriteLine("  18 cell rules, 17 items; Section ID branches and permanent forms checked");
    }
    private static void KnownRoute(MagRecipe recipe, JsonElement catalog, JsonElement tables)
    {
        var route = MagRecipeValidator.Replay(recipe, catalog, tables);
        Check(route.Found && route.Steps.Length == 551, "Known Sato path changed");
        var last = route.Steps[^1].State;
        Check(last.Form == 63 && last.Level == 100 && last.Stats.Select(x => x / 100).SequenceEqual(new[] { 5, 50, 45, 0 }) && last.PB.SequenceEqual(new[] { 4, 3, 0 }), "Known Sato outcome changed");
        var summary = MagRouteAnalysis.Summarize(route, new MagPlanner.Character(9, 0));
        Check(summary.BaseCost == 83700 && summary.Transfers == 0 && summary.ItemChanges == 7, "Known Sato route accounting changed");
    }
    private static void AllRecipes(MagRecipe[] recipes, JsonElement catalog, JsonElement tables)
    {
        int checkedCount = 0, rejected = 0;
        var prices = new[] { 50, 300, 2000, 100, 500, 3600, 60, 60, 300, 500, 5000 };
        foreach (var recipe in recipes)
        {
            try
            {
                var result = MagRecipeValidator.Replay(recipe, catalog, tables);
                Check(result.Found && result.Steps.Length > 0, "Replay failed");
                var last = result.Steps[^1].State;
                Check(last.Form == recipe.TargetForm && last.Stats.Select(v => v / 100).SequenceEqual(recipe.FinalStats) && last.PB.SequenceEqual(recipe.PhotonBlasts), "Final state mismatch");
                Check(result.Steps.Length == recipe.Steps.Sum(s => s.Quantity), "Feed count mismatch");
                Check(result.Steps.All(s => s.State.Level <= 200 && s.State.IQ is >= 0 and <= 200 && s.State.Synchro is >= 0 and <= 120 && s.State.PB.Length <= 3), "State outside limits");
                var summary = MagRouteAnalysis.Summarize(result, new(recipe.Steps[0].ClassIndex, recipe.Steps[0].Section));
                Check(summary.BaseCost == recipe.Steps.Sum(s => s.Quantity * prices[s.Food]), "Cost mismatch");
                var expected = recipe.Steps.GroupBy(s => s.Food).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));
                Check(summary.Shopping.Length == expected.Count && summary.Shopping.All(x => expected.TryGetValue(x.Food, out int q) && x.Count == q), "Shopping list mismatch");
            }
            catch (Exception ex) { rejected++; Console.Error.WriteLine($"  {recipe.Id}: {ex.Message}"); }
            checkedCount++;
            if (checkedCount % 250 == 0) Console.WriteLine($"  Recipes checked: {checkedCount}/{recipes.Length}");
        }
        Console.WriteLine($"  {checkedCount - rejected}/{checkedCount} recipes passed");
        Check(rejected == 0, $"{rejected} recipe(s) failed");
    }
    private static void Planner(MagRecipe reference, JsonElement catalog, JsonElement tables)
    {
        var owner = new MagPlanner.Character(9, 0);
        var allowed = reference.Steps.Select(s => s.Food).Distinct().ToArray();
        var result = MagRecipeSelection.ReplayFreeForOwner(reference, catalog, tables, owner);
        Check(MagRouteAnalysis.Matches(result, owner, owner, 63, true, false, false, reference.FinalStats, reference.PhotonBlasts), "Fixed-owner replay mismatch");
        // FindAdvanced uses the application's deployed Data directory; the project reference copies Data there.
        var (advanced, actualOwner) = MagRecipeSelection.FindAdvanced(catalog, tables, 63, reference.FinalStats, reference.PhotonBlasts, false, allowed, 0, CancellationToken.None);
        Check(MagRouteAnalysis.Matches(advanced, actualOwner, actualOwner, 63, false, true, false, reference.FinalStats, reference.PhotonBlasts), "Advanced planner mismatch");
        Check(advanced.Steps.All(s => allowed.Contains(s.Food) && (s.Feeder ?? actualOwner) == actualOwner), "Food or transfer restriction ignored");
    }
    private static void Search(JsonElement catalog, JsonElement tables)
    {
        var result = MagPlanner.Search(catalog, tables, -1, new[] { 5, 1, 0, 0 }, 0, 0, false, CancellationToken.None, limit: 10, allowed: new[] { 0 });
        Check(result.Found && result.Steps.Length == 3 && result.Steps.All(s => s.Food == 0), "Small deterministic search changed");
        Check(result.Steps[^1].State.Stats.SequenceEqual(new[] { 515, 120, 15, 0 }), "Small search final state changed");
        Throws<OperationCanceledException>(() => MagPlanner.Search(catalog, tables, -1, new[] { 5, 1, 0, 0 }, 0, 0, false, new CancellationToken(true)));
    }
    private static void RouteAccounting()
    {
        var a = new MagPlanner.Character(0, 0); var b = new MagPlanner.Character(9, 0);
        var rare = Fresh(); rare.Form = 63;
        var route = new MagPlanner.Result(true, new MagPlanner.Step[] { new(0, Fresh(), a), new(1, Fresh(), b), new(1, rare, b), new(6, rare.Copy(), a) }, 4);
        var summary = MagRouteAnalysis.Summarize(route, a);
        Check(summary.Transfers == 1 && summary.ItemChanges == 2 && summary.BaseCost == 710, "Route accounting changed");
        Check(summary.Shopping.SequenceEqual(new[] { (0, 1), (1, 2), (6, 1) }), "Shopping list changed");
        Check(MagRouteAnalysis.IsMilestone(9, 10) && MagRouteAnalysis.IsMilestone(34, 36) && !MagRouteAnalysis.IsMilestone(10, 11), "Milestone detection changed");
    }
    private static void Persistence(JsonElement catalog)
    {
        var dir = Path.Combine(Path.GetTempPath(), "PioneerPlanner-Regression-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "mag.json");
            var current = Fresh(); current.Stats[1] = 80;
            var save = new SavedMag { State = current, Undo = new[] { Fresh(), Fresh() }, History = new[] { "2. Monomate — Lv 5", "1. Monomate — Lv 5" }, BatchSizes = new[] { 2 }, BatchNames = new[] { "Monomate" }, ClassIndex = 9, SectionIndex = 0, Exact = true };
            MagSaveService.Write(path, save);
            var loaded = MagSaveService.Read(path, catalog, "Invalid save");
            Check(loaded.Version == 1 && loaded.State.Stats.SequenceEqual(current.Stats) && loaded.State.Synchro == 20 && loaded.Exact && loaded.ClassIndex == 9 && loaded.SectionIndex == 0 && loaded.Undo.Length == 2 && loaded.Undo.All(s => s.Stats.SequenceEqual(new[] { 500, 0, 0, 0 })) && loaded.History.SequenceEqual(save.History), "Save roundtrip changed");
            var batch = MagSaveService.GetBatches(loaded);
            Check(batch.Sizes.SequenceEqual(new[] { 2 }) && batch.Names.SequenceEqual(new[] { "Monomate" }), "Batch metadata mismatch");
            save.BatchSizes = null; save.BatchNames = null;
            MagSaveService.Write(path, save);
            var legacy = MagSaveService.GetBatches(MagSaveService.Read(path, catalog, "Invalid save"));
            Check(legacy.Sizes.SequenceEqual(new[] { 1, 1 }) && legacy.Names.SequenceEqual(new[] { "Monomate", "Monomate" }), "Legacy fallback changed");
            save.Version = 2; MagSaveService.Write(path, save);
            Throws<InvalidDataException>(() => MagSaveService.Read(path, catalog, "Invalid save"));
        }
        finally { Directory.Delete(dir, true); }
    }
    private static void Translations()
    {
        foreach (var key in new[] { "Optimizer.RequireRare", "Optimizer.RareScope", "Optimizer.RareResultScope", "Optimizer.RareRouteHint" })
            Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing rare optimizer translation: " + key);
        Check(Loc.T("Mag.LEVEL", true) == "NIVEAU +" && Loc.T("Mag.LEVEL", false) == "LEVEL +", "Level translation changed");
        Check(Loc.T("Mag.PhotonBlast.Farlla", true) == "Inflige des dégâts aux ennemis autour du personnage." && Loc.T("Mag.PhotonBlast.Farlla", false) == "Damages enemies around the character.", "Farlla translation changed");
        foreach (var key in new[] { "Character.LevelLabel", "Character.Experience", "Character.CommonMaterials", "Character.OverBudget", "Character.MagLevel", "Character.UnitsEquipped", "Character.MaxReference", "Character.Progress", "Character.ExcessPoints", "Character.CapReached", "Character.PointsRemaining", "Character.ToReference", "Character.ReferenceReached", "Character.DashboardScope" })
            Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing dashboard translation: " + key);
        foreach (var id in new[] { "Farlla", "Estlla", "Golla", "Pilla", "Leilla", "MyllaYoulla" })
        {
            var key = "Mag.PhotonBlast." + id;
            Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing PB translation: " + key);
        }
    }
}
