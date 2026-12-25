using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void CombinationLinkTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        var enemies = EnemyCatalog.Load(Path.Combine(data, "enemies.json"));
        Run("Combination links: exact identities, localized spans and preserved requirements", () =>
        {
            foreach (bool french in new[] { false, true })
            {
                var browser = new EncyclopediaBrowser(catalog, french);
                var star = browser.Search("030E09", ItemSection.All).Single(r => r.Id == "030E09");
                var recipes = catalog.Equipment.MaterialRecipes(star.Id);
                var facts = browser.Facts(star).Where(f => f.Label == Loc.T("Combination.Recipe", french)).ToArray();
                Check(facts.Length == recipes.Count && facts.Length == 5, "Star Amplifier recipe count");
                for (int i = 0; i < facts.Length; i++)
                {
                    var recipe = recipes[i]; var fact = facts[i];
                    Check(fact.Links.Select(l => l.ItemId).SequenceEqual(new[] { recipe.Base, recipe.Result }), "Wrong recipe identity");
                    Check(fact.Value.Contains("\n"), "Requirements lost");
                    if (recipe.Level.HasValue) Check(fact.Value.Contains(Loc.T("Combination.Level", french).Split('{')[0]), "Level requirement lost");
                    if (recipe.Grind.HasValue) Check(fact.Value.Contains(Loc.T("Combination.Grind", french).Split('{')[0]), "Grind requirement lost");
                }
                int count = 0;
                foreach (var fact in browser.Search(null, ItemSection.All).SelectMany(r => browser.Facts(r)))
                {
                    int offset = 0;
                    foreach (var link in fact.Links)
                    {
                        var target = catalog.Find(link.ItemId);
                        Check(target is { Placeholder: false } && link.Start >= offset && link.Length > 0 && link.Start + link.Length <= fact.Value.Length, "Invalid link span");
                        Check(fact.Value.Substring(link.Start, link.Length) == target!.Name(french).Trim(), "Localized link text differs");
                        Check(browser.Search(link.ItemId, ItemSection.All).Any(r => r.Id == link.ItemId), "Link cannot resolve exact target");
                        offset = link.Start + link.Length; count++;
                    }
                }
                Check(count >= 112, "Missing combination link coverage");
            }
        });
        Run("Combination links: WPF preview follows either endpoint without replacing source view", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                EncyclopediaPreviewWindow? preview = null;
                try
                {
                    var source = new ItemEncyclopediaView(catalog);
                    Check(source.NavigateToItem("030E09"), "Cannot select Star Amplifier");
                    preview = new EncyclopediaPreviewWindow(catalog, enemies);
                    Check(preview.TryPresentItem("030E09", 0), "Cannot open combination preview");
                    var browser = new EncyclopediaBrowser(catalog, Loc.Language == "fr");
                    var star = browser.Search("030E09", ItemSection.All).Single(r => r.Id == "030E09");
                    var recipe = browser.Facts(star).First(f => f.Links.Count() == 2);
                    string Selected(ItemEncyclopediaView view) => ((ItemRow)((ListBox)view.FindName("Results")).SelectedItem).Id;
                    // WPF can normalize line endings and the Text property is not
                    // the source of truth for a TextBlock built from rich inlines.
                    string Normalize(string value) => value.Replace("\r\n", "\n").Replace('\r', '\n');
                    string InlineText(Inline inline) => inline switch
                    {
                        System.Windows.Documents.Run run => run.Text,
                        Span span => string.Concat(span.Inlines.Cast<Inline>().Select(InlineText)),
                        LineBreak => "\n",
                        _ => throw new InvalidOperationException("Unexpected recipe inline: " + inline.GetType().Name)
                    };
                    string Rendered(TextBlock block) => Normalize(string.Concat(block.Inlines.Cast<Inline>().Select(InlineText)));
                    foreach (int i in new[] { 0, 1 })
                    {
                        Check(preview.TryPresentItem(star.Id, 0), "Cannot reopen material");
                        var view = (preview.CurrentView as ItemEncyclopediaView ?? throw new InvalidOperationException("Expected ItemEncyclopediaView in preview"));
                        var block = new TextBlock();
                        view.RenderFactValue(block, recipe);
                        var links = block.Inlines.OfType<Hyperlink>().ToArray();
                        Check(links.Length == 2, "Recipe hyperlink count changed: " + links.Length);
                        Check(Rendered(block) == Normalize(recipe.Value), "Rendered recipe text or requirements changed");
                        for (int j = 0; j < links.Length; j++)
                        {
                            var expected = recipe.Links.ElementAt(j);
                            Check(InlineText(links[j]) == recipe.Value.Substring(expected.Start, expected.Length), "Wrong rendered endpoint label");
                        }
                        Check(!preview.BackButton.IsEnabled && preview.BackButton.Visibility == Visibility.Collapsed, "New root retained history");
                        links[i].RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, links[i]));
                        Check(Selected((preview.CurrentView as ItemEncyclopediaView ?? throw new InvalidOperationException("Expected ItemEncyclopediaView in preview"))) == recipe.Links.ElementAt(i).ItemId, "Wrong endpoint opened");
                        Check(Selected(source) == star.Id, "Source selection changed");
                        Check(preview.BackButton.IsEnabled && preview.BackButton.Visibility == Visibility.Visible, "Back unavailable after following link");
                        var current = preview.CurrentView;
                        Check(!preview.TryPresentItem("UNKNOWN", 0) && ReferenceEquals(preview.CurrentView, current), "Invalid target replaced preview");
                        preview.RefreshLanguage();
                        Check(Selected((preview.CurrentView as ItemEncyclopediaView ?? throw new InvalidOperationException("Expected ItemEncyclopediaView in preview"))) == recipe.Links.ElementAt(i).ItemId, "Language refresh lost target");
                        Check(preview.BackButton.IsEnabled, "Refresh or invalid link discarded history");
                        preview.BackButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, preview.BackButton));
                        Check(ReferenceEquals(preview.CurrentView, view) && Selected((preview.CurrentView as ItemEncyclopediaView ?? throw new InvalidOperationException("Expected ItemEncyclopediaView in preview"))) == star.Id, "Back did not restore original material view");
                        Check(!preview.BackButton.IsEnabled && !preview.GoBack(), "Back available at root");
                    }
                    var plain = new TextBlock();
                    source.RenderFactValue(plain, new ItemFact("Test", "Aucun lien"));
                    Check(Rendered(plain) == "Aucun lien" && !plain.Inlines.OfType<Hyperlink>().Any(), "Plain fact changed");
                }
                catch (Exception ex) { failure = ex; }
                finally { preview?.Close(); }
            };
            exercise();
            if (failure != null) throw failure;
        });
    }
}
