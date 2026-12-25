using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void WeaponTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var en = new EncyclopediaBrowser(catalog, false);
        var fr = new EncyclopediaBrowser(catalog, true);
        var full = new WeaponFilter(Scope: WeaponScope.AllCodes);
        var all = en.Search(null, ItemSection.Weapon, full);
        var byId = all.ToDictionary(r => r.Id, StringComparer.Ordinal);
        WeaponData W(string id) => byId[id].Weapon!;
        string Fact(string id, string key) => en.Facts(byId[id]).Single(f => f.Label == Loc.T(key, false)).Value;
        string[] Eligible(string id) => GameConstants.Classes.Where(c => W(id).CanEquip(c) == true).ToArray();

        Run("Weapons: GameCube reference stats, base stars, zero versus missing", () =>
        {
            Check(W("004500") is { Family: WeaponFamily.Rifle, Stars: 10, MinAtp: 240, MaxAtp: 250,
                Ata: 60, Mst: 0, Grind: 9, NeedAta: 162, NeedAtp: 0, NeedMst: 0 }, "Frozen Shooter");
            Check(W("001200") is { Family: WeaponFamily.Rifle, Stars: 10, MinAtp: 1, MaxAtp: 110,
                Ata: 40, Grind: 40, NeedAta: 135 }, "Spread Needle");
            Check(W("000100") is { Family: WeaponFamily.Saber, Stars: 0, MinAtp: 40, MaxAtp: 55,
                Ata: 30, Grind: 35, NeedAtp: 30 }, "Saber zero stars");
            Check(W("000700") is { Stars: 1, NeedAta: 72, Grind: 65 }, "Rifle");
            Check(W("000A00") is { NeedMst: 50, Stars: 0 }, "Cane");
            Check(W("002800") is { Reversed: true, MinAtp: 280, MaxAtp: 310 } &&
                W("003700") is { Reversed: true, MinAtp: 160, MaxAtp: 170 }, "GC range exceptions");
            Check(catalog.Find("002800")!.Parameters.GetProperty("ATPMin").GetInt32() == 310, "Source mutated");
        });

        Run("Weapons: profession, species, sex and reachable class caps", () =>
        {
            Check(Eligible("004500").SequenceEqual(new[] { "RAmar", "RAmarl", "RAcast", "RAcaseal" }), "Rangers");
            Check(Eligible("001200").SequenceEqual(Eligible("004500")), "Needle mask");
            Check(Eligible("003D00").SequenceEqual(new[] { "HUcast", "HUcaseal" }), "Android Hunters");
            Check(Eligible("006900").SequenceEqual(new[] { "HUnewearl" }), "Newman female Hunter");
            Check(Eligible("009700").SequenceEqual(new[] { "HUmar", "HUcast" }), "Male Hunters");
            Check(Eligible("004200").SequenceEqual(new[] { "RAmar", "RAcast" }), "Male Rangers");
            Check(Eligible("000100").Length == 12 && Eligible("000A00").Length == 4, "Standard classes");
            Check(EquipmentClasses.Allowed(W("00A900").Flags, "FOnewearl") == true &&
                W("00A900").CanEquip("FOnewearl") == false, "ATP cap ignored");
            Check(EquipmentClasses.Allowed(null, "HUmar") == null && EquipmentClasses.Allowed(0, "HUmar") == false &&
                EquipmentClasses.Allowed(255, "fiction") == null, "Unknown mask/class handling");
        });

        Run("Weapons: special overrides, signed boosts and technique effects", () =>
        {
            Check(W("004500").Special == 0 && Fact("004500", "Weapon.Special") == Loc.T("Weapon.Action.Freeze", false),
                "A zero generic special suppressed freeze");
            Check(Fact("001200", "Weapon.Special").StartsWith("Seize") && W("001200").Bonuses.Contains(("EVP", -30)),
                "Seize or negative EVP");
            Check(Fact("001000", "Weapon.Special") == Loc.T("Weapon.Action.Oroti", false), "Nonzero special override");
            Check(Fact("004D00", "Weapon.Special") == Loc.T("Weapon.Action.Drill", false), "Belra override");
            Check(W("000C04").Mst == 25 && W("000A04").Bonuses.Contains(("EVP", 25)), "MST/EVP confusion");
            Check(W("000A04").Techniques.Single() == (0, 40, false, false), "Foie boost rounding");
            Check(W("005700").Techniques.Single() == (18, 0, false, true), "Megid is piercing, not damage");
            Check(W("001D00").Techniques.Count == 3 && W("001D00").Bonuses.Contains(("DFP", 50)), "Psycho Wand");
            Check(W("000205").PartialBonus && !W("000205").Bonuses.Any(x => x.Stat == "EVP"), "Unverified second slot");
        });

        Run("Weapons: six AGITO, distinct replicas and name collisions", () =>
        {
            var variants = fr.Search("AGITO", ItemSection.Weapon).Where(r => r.Name == "AGITO").ToArray();
            Check(variants.Length == 6 && variants.All(r => r.Weapon!.Family == WeaponFamily.Katana), "AGITO family");
            Check(variants.Select(r => r.Weapon!.MaxAtp).SequenceEqual(new int?[] { 480, 500, 430, 410, 460, 460 }), "AGITO ATP");
            Check(W("001001") is { Stars: 11, Grind: 0, Ata: 45, NeedAtp: 500 } && Eligible("001001").Length == 4, "1975");
            Check(variants.Skip(1).All(r => r.Weapon!.Stars == 10) && Fact("001001", "Weapon.Special").StartsWith("Dim"), "Replicas");
            Check(en.Search("FLOWEN'S SWORD", ItemSection.Weapon).Length == 10 &&
                  en.Search("DB's SWORD", ItemSection.Weapon).Length == 9, "Replica models merged");
            Check(W("000D02").Access == WeaponAccess.Online && W("009B00").Access == WeaponAccess.Referenced,
                "NEI'S CLAW variants conflated");
        });

        Run("Weapons: ES suffixes are configurations, never discarded or copied from base", () =>
        {
            Check(en.Search("axe", ItemSection.Weapon).Count(r => r.Name == "AXE") == 1, "AXE clutter");
            Check(en.Search("axe", ItemSection.Weapon, full).Count(r => r.Name == "AXE") == 17, "AXE data lost");
            Check(en.Search(" 00a90a ", ItemSection.All).Single().Id == "00A90A", "Exact hidden lookup");
            Check(Fact("00A901", "Weapon.Special") == "Jellen" && Fact("00A90A", "Weapon.Special") == "Hell" &&
                  Fact("00A910", "Weapon.Special") == "King's", "ES suffix mapping");
            Check(W("007D00").MaxAtp == 180 && W("007D10").MaxAtp == 200 &&
                  W("008700").MaxAtp == 170 && W("008710").MaxAtp == 150, "Per-code ATP lost");
            Check(W("007000").CanEquip("HUcast") == true && W("007004").CanEquip("HUcast") == false, "Per-code mask lost");
            Check(all.Count(r => r.Warning?.Contains(Loc.T("Weapon.EsClasses", false)) == true) == 72 &&
                  all.Count(r => r.Warning?.Contains(Loc.T("Weapon.EsDelta", false)) == true) == 2, "Missing ES difference warnings");
            foreach (var row in all.Where(x => x.Weapon!.Access == WeaponAccess.EsOption))
                Check(W(row.Id[..4] + "00").Access == WeaponAccess.EsBase && row.Warning != null &&
                    Fact(row.Id, "Weapon.Special") != Loc.T("Weapon.Unknown", false), "Incomplete ES " + row.Id);
        });

        Run("Weapons: GC visibility, historical online items, technical and unavailable codes", () =>
        {
            ItemRow[] Scope(WeaponScope scope) => en.Search(null, ItemSection.Weapon, new WeaponFilter(Scope: scope));
            Check(all.Length == 789 && byId.Count == 789 && all.All(r => ReferenceEquals(r.Item, catalog.Find(r.Id))), "Code coverage");
            Check(Scope(WeaponScope.Normal).Length == 305 && Scope(WeaponScope.Documented).Length == 305, "Default count");
            Check(Scope(WeaponScope.Online).Length == 51 && Scope(WeaponScope.EsOptions).Length == 480 &&
                Scope(WeaponScope.Uncertain).Length == 480, "Online or uncertain count");
            Check(Scope(WeaponScope.Unavailable).Select(r => r.Id).OrderBy(x => x)
                .SequenceEqual(new[] { "009D00", "009E00", "009F00" }), "Dark items");
            Check(en.Search("DARK FLOW", ItemSection.All).Length == 0 && W("004501").Access == WeaponAccess.Online, "Default visibility");
            var slot = Scope(WeaponScope.Technical).Single();
            Check(slot.Id == "00AA00" && slot.Weapon!.Grind == null && en.Facts(slot).Count == 3, "Sentinel leak");
            Check(catalog.Find("000000") == null, "Invented raw-only ID");
        });

        Run("Weapons: combined filters, stable numeric ordering and category isolation", () =>
        {
            var filter = new WeaponFilter(WeaponFamily.Rifle, 10, "RAmar", Sort: WeaponSort.MaxAtp);
            var rows = en.Search(null, ItemSection.Weapon, filter);
            Check(rows.Any(x => x.Id == "004500") && rows.Any(x => x.Id == "001200") &&
                rows.All(x => x.Weapon!.Stars == 10 && x.Weapon.Family == WeaponFamily.Rifle), "Combined filter");
            Check(en.Search("004500", ItemSection.Weapon, filter with { Class = "HUmar" }).Length == 0, "Exact bypassed class");
            Check(en.Search("Sato", ItemSection.Mag, filter).Single().Id == "023F", "Weapon filter leaked into MAGs");
            Check(en.Search("000100", ItemSection.Weapon, new WeaponFilter(Stars: 0)).Length == 1, "Zero star filter");
            foreach (var sort in Enum.GetValues<WeaponSort>().Skip(1))
            {
                var sorted = en.Search(null, ItemSection.Weapon, full with { Sort = sort });
                Check(sorted.Last().Id == "00AA00", "Unknown must sort last");
                var values = sorted.Select(r => r.Weapon!.SortValue(sort)).Where(v => v.HasValue).Select(v => v!.Value).ToArray();
                bool ascending = sort is WeaponSort.NeedAtp or WeaponSort.NeedAta or WeaponSort.NeedMst;
                Check(values.SequenceEqual(ascending ? values.OrderBy(x => x) : values.OrderByDescending(x => x)), "Order " + sort);
            }
        });

        Run("Weapons: incomplete records, unknown codes and absent companion tables", () =>
        {
            using var doc = JsonDocument.Parse("""
                {"schema_version":1,"items":{"00FE01":{"category":"weapon","text_id":99999,
                "name":{"fr":"Épreuve","en":"Trial"},"placeholder_name":false,
                "parameters":{"ATA":0,"MST":0,"WeaponKind":255,"MaxGrind":255,"UsabilityFlags":255,"Special":0}}}}
                """);
            var browser = new EncyclopediaBrowser(EncyclopediaCatalog.Parse(doc.RootElement), false);
            var row = browser.Search("epreuve", ItemSection.Weapon).Single();
            Check(row.Id == browser.Search("TRIAL", ItemSection.All).Single().Id && row.Warning != null, "Unknown search");
            Check(row.Weapon is { Access: WeaponAccess.Unknown, Ata: 0, Mst: null, NeedAta: null, Stars: null,
                Family: null, Grind: null } && row.Weapon.CanEquip("HUmar") == null, "Invented missing information");
            Check(browser.Facts(row).Any(f => f.Label == "ATA" && f.Value == "0") &&
                browser.Facts(row).Any(f => f.Label == "Special attack" && f.Value == "Unknown"), "Zero versus unknown");
            Check(browser.Search(null, ItemSection.Weapon, new WeaponFilter(Scope: WeaponScope.Uncertain)).Length == 1,
                "Unreviewed item hidden");
        });

        Run("Weapons: bilingual labels, descriptions and complete data consistency", () =>
        {
            foreach (var (browser, french) in new[] { (en, false), (fr, true) })
            {
                foreach (var key in Enum.GetValues<WeaponScope>().Select(x => "Weapon.Scope." + x)
                    .Concat(Enum.GetValues<WeaponSort>().Select(x => "Weapon.Sort." + x)))
                    Check(Loc.T(key, french) != key, "Missing filter translation " + key);
                foreach (var row in browser.Search(null, ItemSection.Weapon, full))
                {
                    var facts = browser.Facts(row);
                    Check(facts.All(f => !f.Label.StartsWith("Weapon.") && !f.Value.Contains("Weapon.") &&
                        !f.Value.Contains("UnknownA") && !string.IsNullOrWhiteSpace(f.Value)), "Raw or missing field " + row.Id);
                    if (row.Item.Placeholder) continue;
                    var w = row.Weapon!;
                    Check(w.Family.HasValue && w.Stars.HasValue && w.MinAtp <= w.MaxAtp &&
                        GameConstants.Classes.All(c => w.CanEquip(c).HasValue), "Unexpected missing data " + row.Id);
                    var descriptions = facts.Where(f => f.Label == Loc.T("Items.Description", french)).ToArray();
                    var description = row.Item.Description(french);
                    Check(description == null ? descriptions.Length == 0 :
                        descriptions.Length == 1 && descriptions[0].Value == description, "Active-language description " + row.Id);
                }
            }
        });

        Run("Weapons: all 19 family counts and presentation colors", () =>
        {
            foreach (var (browser, french) in new[] { (en, false), (fr, true) })
            {
                Check(browser.WeaponCategories.Count == 19 && browser.WeaponCategories.Sum(c => c.Count) == 305,
                    "Family counts do not cover the normal catalog");
                foreach (var c in browser.WeaponCategories)
                {
                    var rows = browser.Search(null, ItemSection.Weapon, new WeaponFilter(c.Family));
                    Check(c.IsFamily && c.Count == rows.Length && rows.All(r => r.Weapon!.Family == c.Family) &&
                        c.Label == Loc.T("Items." + c.Family, french), "Family count/filter mismatch " + c.Family);
                }
                var needle = browser.Facts(browser.Search("001200", ItemSection.Weapon).Single());
                Check(needle.Any(f => f.Stat == "Rarity" && f.Value == "10 ★") &&
                    needle.Any(f => f.Label == "EVP" && f.Stat == "Negative" && f.Value == "-30"), "Color semantics");
                Check(Loc.T("Items.ToggleFamilies", french) != "Items.ToggleFamilies", "Missing expand translation");
            }
        });

        Run("Weapons: WPF filter state, switching sections, localization refresh and reset", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var view = new ItemEncyclopediaView(catalog);
                    var categories = (ListBox)view.FindName("CategoryList");
                    var list = (ListBox)view.FindName("Results");
                    var family = (ComboBox)view.FindName("FamilyFilter");
                    var access = (ComboBox)view.FindName("AccessFilter");
                    var sort = (ComboBox)view.FindName("SortFilter");
                    var box = (TextBox)view.FindName("Query");
                    void Go(ItemSection s) => categories.SelectedItem = categories.Items.Cast<ItemCategory>().Single(c => c.Section == s && !c.IsFamily);
                    Go(ItemSection.Weapon);
                    Check(list.Items.Count == 305 && categories.Items.Count == 27, "Normal expanded view");
                    categories.SelectedItem = categories.Items.Cast<ItemCategory>().Single(c => c.Family == WeaponFamily.Rifle);
                    Check(Equals(family.SelectedValue, WeaponFamily.Rifle) && list.Items.Cast<ItemRow>().All(r => r.Weapon!.Family == WeaponFamily.Rifle),
                        "Sidebar family did not update advanced filter");
                    var rifleCount = list.Items.Count;
                    Check(rifleCount == 22, "Unexpected Rifle count");
                    ItemCategory Root() => categories.Items.Cast<ItemCategory>().Single(c => c.IsWeaponRoot);
                    Check(!view.TryToggleCategory((ItemCategory)categories.SelectedItem), "Family row must not toggle root");
                    Check(view.TryToggleCategory(Root()), "Root row should toggle");
                    Check(categories.Items.Count == 8 && list.Items.Count == rifleCount &&
                        (categories.SelectedItem as ItemCategory)?.IsWeaponRoot == true &&
                        Equals(family.SelectedValue, WeaponFamily.Rifle), "Collapse lost the family filter");
                    view.RefreshLanguage();
                    Check(categories.Items.Count == 8 && list.Items.Count == rifleCount, "Language refresh reopened the family menu");
                    Check(view.TryToggleCategory(Root()), "Selected root should reopen");
                    Check(categories.Items.Count == 27 && (categories.SelectedItem as ItemCategory)?.Family == WeaponFamily.Rifle,
                        "Expand lost selected family");
                    Go(ItemSection.Weapon);
                    Check(list.Items.Count == 305 && Equals(family.SelectedValue, -1), "Programmatic root selection must clear the family");
                    Check(view.TryToggleCategory(Root()) && categories.Items.Count == 8 && list.Items.Count == 305,
                        "Click on already selected root must collapse");
                    Check(view.TryToggleCategory(Root()) && categories.Items.Count == 27 && list.Items.Count == 305,
                        "Second root click must reopen");
                    ((Button)view.FindName("ToggleFilters")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    box.Text = "AXE";
                    family.SelectedValue = WeaponFamily.Saber;
                    Check(list.Items.Count == 1 && (categories.SelectedItem as ItemCategory)?.Family == WeaponFamily.Saber,
                        "Family change did not update sidebar or remove VICTOR AXE");
                    access.SelectedValue = WeaponScope.AllCodes;
                    Check(list.Items.Count == 17, "Changing scope should not require retyping the query");
                    sort.SelectedValue = WeaponSort.Ata;
                    Check(list.Items.Cast<ItemRow>().All(r => r.Preview?.Contains("50") == true), "Missing ATA sort preview");
                    Go(ItemSection.Mag);
                    Check(list.Items.Count == 0, "Stale results");
                    Go(ItemSection.Weapon);
                    view.RefreshLanguage();
                    Check(list.Items.Count == 17 && Equals(sort.SelectedValue, WeaponSort.Ata) &&
                        Equals(access.SelectedValue, WeaponScope.AllCodes), "Filters lost");
                    ((Button)view.FindName("ResetWeapons")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(list.Items.Count == 2 && box.Text == "AXE" && (categories.SelectedItem as ItemCategory)?.IsWeaponRoot == true,
                        "Reset must retain query and show AXE + VICTOR AXE");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw new InvalidOperationException("Weapon view check failed", failure);
        });
    }
}
