using System;
using System.Globalization;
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
    private static void EncyclopediaTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var fr = new EncyclopediaBrowser(catalog, true);
        var en = new EncyclopediaBrowser(catalog, false);

        Run("Encyclopedia: exhaustive, disjoint categories and hidden placeholders", () =>
        {
            Check(fr.Categories.Select(c => c.Count).SequenceEqual(new[] { 793, 305, 53, 133, 72, 66, 44, 120 }),
                "Section counts or order changed");
            var all = fr.Search(null, ItemSection.All);
            var sections = fr.Categories.Skip(1).SelectMany(c => fr.Search("", c.Section)).ToArray();
            Check(sections.Length == all.Length && sections.Select(x => x.Id).ToHashSet().SetEquals(all.Select(x => x.Id)),
                "Sections lost or duplicated a code");
            Check(all.All(x => !x.Item.Placeholder && ReferenceEquals(catalog.Find(x.Id), x.Item)), "Catalog identity lost");
            Check(catalog.All.Where(x => x.Placeholder && x.Category != "weapon").All(x => fr.Search(x.Id, ItemSection.All).All(r => r.Id != x.Id)),
                "Explicit code exposed a placeholder");
            Check(fr.Search("030B00", ItemSection.Consumable).Single().Id == "030B00", "Material missing");
            Check(fr.Search("030D00", ItemSection.Other).Single().Id == "030D00", "Enemy part missing");
            Check(fr.Search("030E13", ItemSection.Consumable).Length == 0, "Kit misclassified");
        });

        Run("Encyclopedia: bilingual search, code precedence, sorting and empty results", () =>
        {
            Check(fr.Search("  gEnEsIs  ", ItemSection.Mag).Single().Name == "MEGA DRIVE", "English alias lost");
            Check(en.Search("mega drive", ItemSection.Mag).Single().Name == "GENESIS", "French alias lost");
            Check(en.Search("023f00", ItemSection.Mag).Single().Id == "023F", "Packed code lost");
            Check(fr.Search("023F01", ItemSection.All).Length == 0, "Invalid MAG suffix matched");
            var matches = fr.Search("0200", ItemSection.All);
            Check(matches.Length > 1 && EncyclopediaBrowser.Select(matches, "010200", "0200")?.Id == "0200",
                "Exact MAG code did not win over substring matches");
            var empty = fr.Search("God/Ability", ItemSection.Weapon);
            Check(empty.Length == 0 && EncyclopediaBrowser.Select(empty, "010320", null) == null, "Stale selection");
            foreach (var (browser, culture) in new[] { (fr, "fr-FR"), (en, "en-US") })
            {
                var rows = browser.Search("  ", ItemSection.All);
                var comparer = StringComparer.Create(CultureInfo.GetCultureInfo(culture), true);
                Check(rows.SequenceEqual(rows.OrderBy(r => r.Name, comparer).ThenBy(r => r.Id, StringComparer.Ordinal)),
                    "Incorrect localized order or unstable tie");
            }
        });

        Run("Encyclopedia: same-name variants, previews and stable selection", () =>
        {
            var agito = fr.Search("agito", ItemSection.Weapon).Where(r => r.Name == "AGITO").ToArray();
            Check(agito.Select(r => r.Id).SequenceEqual(new[] { "001001", "001002", "001003", "001004", "001005", "001006" }),
                "AGITO codes merged or reordered");
            Check(agito[0].Preview?.Contains("1975") == true && agito[1].Preview?.Contains("1983") == true,
                "Variant description missing");
            Check(EncyclopediaBrowser.Select(en.Search("agito", ItemSection.All), "001005", null)?.Id == "001005",
                "Language switch selected a different variant");
            Check(EncyclopediaBrowser.Select(agito, "023F", null)?.Id == "001001", "Missing fallback");
            var sameText = fr.Search("0070", ItemSection.Weapon, new WeaponFilter(Scope: WeaponScope.AllCodes)).Where(x => x.Id.StartsWith("0070", StringComparison.Ordinal)).ToArray();
            Check(sameText.Length == 17 && sameText.All(r => r.Warning != null), "Shared-text variants lost or unflagged");
        });

        Run("Encyclopedia: localized facts, optional descriptions and no raw game fields", () =>
        {
            var sato = fr.Facts(fr.Search("023F00", ItemSection.Mag).Single());
            Check(sato.Any(f => f.Label == "Identifiant interne" && f.Value == "023F") &&
                  sato.Any(f => f.Label == "Table d’alimentation" && f.Value == "6") &&
                  sato.Any(f => f.Value == Loc.T("Mag.EpisodeIIRare", true)), "Sato facts incorrect");
            Check(fr.Facts(fr.Search("GENESIS", ItemSection.Mag).Single()).Any(f => f.Value == "GENESIS"), "Alternate name lost");
            Check(catalog.Find("000100")!.Description(true) == "Épée avec une lame en Photon. Attaque 1 ennemi.", "French wrapping");
            Check(catalog.Find("001700")!.Description(false)?.Contains("10%.") == true, "Escaped percent lost");
            Check(catalog.Find("010320")!.Description(true) == null && catalog.Find("01024F")!.Description(false) == null &&
                  catalog.Find("023F")!.Description(true) == null && catalog.Find("031208")!.Description(false) == null,
                "Unresolved format or missing text leaked");
            using var sample = JsonDocument.Parse("""
                {"schema_version":1,"items":{"030000":{"category":"tool","text_id":1,
                "name":{"en":"Test","fr":"Épreuve"},"parameters":{"UnknownA1":999},"placeholder_name":false}}}
                """);
            var small = new EncyclopediaBrowser(EncyclopediaCatalog.Parse(sample.RootElement), false);
            var sampleFacts = small.Facts(small.Search("epreuve", ItemSection.All).Single());
            Check(!sampleFacts.Any(f => f.Label == "Catalog description" || f.Value == "999"), "Missing text or raw parameter shown");
        });

        Run("Encyclopedia: uncertainty notices and bilingual labels across the full catalog", () =>
        {
            foreach (var (browser, french) in new[] { (fr, true), (en, false) })
            {
                foreach (var key in new[] { "Items.Source", "Items.Scope", "Items.LoadError", "Items.Search", "Items.OneResult",
                    "Items.Results", "Items.Clear", "Items.Empty", "Items.NoSelection", "Items.Nav", "Items.Open", "Items.Details",
                    "Items.Categories", "Items.SpecialWarning", "Items.SharedWarning", "L005", "Home.Library", "Home.Tools" })
                    Check(Loc.T(key, french) != key && !string.IsNullOrWhiteSpace(Loc.T(key, french)), "Missing " + key);
                foreach (var id in new[] { "0230", "010227", "030E01", "031002" })
                    Check(browser.Search(id, ItemSection.All).Single(r => r.Id == id).Warning == Loc.T("Items.SpecialWarning", french),
                        "Review flag missing for " + id);
                foreach (var id in new[] { "009D00", "009E00", "009F00" })
                    Check(browser.Search(id, ItemSection.All).Single(r => r.Id == id).Warning == Loc.T("Weapon.Note.Unavailable", french),
                        "GameCube exclusion missing for " + id);
                foreach (var row in browser.Search(null, ItemSection.All).Where(r => r.Weapon == null)
                    .Concat(browser.Search(null, ItemSection.Weapon, new WeaponFilter(Scope: WeaponScope.AllCodes))))
                {
                    var facts = browser.Facts(row);
                    Check(facts.Any(f => f.Label == Loc.T("Items.Code", french) && f.Value == row.Id), "Missing ID " + row.Id);
                    Check(facts.All(f => !string.IsNullOrWhiteSpace(f.Value) && !f.Label.StartsWith("Items.") &&
                        !f.Value.StartsWith("Items.") && !f.Value.StartsWith("Mag.") &&
                        !f.Value.Contains("%d") && !f.Value.Contains("%05d") && !f.Value.Contains("%%")), "Invalid fact " + row.Id);
                }
            }
        });

        Run("Encyclopedia: WPF view, filtering, selection, empty state and virtualization", () =>
        {
            // Exercise the compiled UserControl on an STA without opening MainWindow,
            // reading personal saves or changing the persisted language.
            Exception? failure = null;
            Action exercise = () =>
            {
                try
                {
                    var view = new ItemEncyclopediaView(catalog);
                    var list = (ListBox)view.FindName("Results");
                    var categories = (ListBox)view.FindName("CategoryList");
                    var search = (TextBox)view.FindName("Query");
                    var facts = (ItemsControl)view.FindName("Facts");
                    var details = (ScrollViewer)view.FindName("Details");
                    Check(list.Items.Count == 793 && categories.Items.Count == 8, "Initial view incomplete");
                    Check(VirtualizingPanel.GetIsVirtualizing(list) &&
                        VirtualizingPanel.GetVirtualizationMode(list) == VirtualizationMode.Recycling &&
                        ScrollViewer.GetCanContentScroll(list), "List virtualization disabled");
                    search.Text = "AGITO";
                    Check(list.Items.Count == 7, "Expected six AGITO plus OROTIAGITO");
                    list.SelectedItem = list.Items.Cast<ItemRow>().Single(r => r.Id == "001006");
                    view.RefreshLanguage();
                    Check(((ItemRow)list.SelectedItem).Id == "001006" && facts.Items.Cast<ItemFact>().Any(f => f.Value == "001006"),
                        "Refresh changed the selected code or details");
                    categories.SelectedItem = categories.Items.Cast<ItemCategory>().Single(c => c.Section == ItemSection.Mag);
                    Check(list.Items.Count == 0 && facts.Items.Count == 0 && details.Visibility == Visibility.Collapsed,
                        "Empty results retained stale details");
                    search.Text = "023f00";
                    Check(((ItemRow)list.SelectedItem).Id == "023F" && details.Visibility == Visibility.Visible, "Selection did not recover");
                }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw new InvalidOperationException("WPF view check failed", failure);
        });
    }
}
