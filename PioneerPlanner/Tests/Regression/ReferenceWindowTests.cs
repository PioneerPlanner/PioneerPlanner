using System.IO;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void ReferenceWindowTests(string data)
    {
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
        {
            if (node is T t) yield return t;
            foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                foreach (var result in Find<T>(child)) yield return result;
        }
        Run("Portraits: shared frozen image and missing file fallback", () =>
        {
            var a=new Image();
            var b=new Image();
            MagVisuals.ShowArt(a,"Enemies","SAVAGE_WOLF_U",140);
            MagVisuals.ShowArt(b,"Enemies","SAVAGE_WOLF_U",80);
            Check(a.Source is {IsFrozen:true} && ReferenceEquals(a.Source,b.Source) && b.Width==80,"Reuse");
            MagVisuals.ShowArt(b,"Enemies","__missing__",80);
            Check(b.Source==null && b.Visibility==Visibility.Collapsed,"Missing image");
        });
        Run("Portraits: eviction respects decoded pixel budget", () =>
        {
            int calls=0;
            System.Windows.Media.Imaging.BitmapSource Create(string path)
            {
                calls++;
                return new System.Windows.Media.Imaging.WriteableBitmap(512,512,96,96,System.Windows.Media.PixelFormats.Bgra32,null);
            }
            string prefix=Guid.NewGuid().ToString();
            for(int i=0;i<25;i++) PortraitCache.Get(prefix+i,Create);
            PortraitCache.Get(prefix+24,Create);
            PortraitCache.Get(prefix+0,Create);
            Check(calls==26 && PortraitCache.EstimatedBytes<=PortraitCache.Budget,"Eviction");
        });
        Run("Enemy: Ill Gill portrait appears in Episode II and clears on change", () =>
        {
            var view = new EnemyEncyclopediaView(EnemyCatalog.Load(Path.Combine(data,"enemies.json")));
            view.RestoreDisplay(new EnemyDisplaySettings(1,2,"Ultimate","Offline"));
            var rows = view.EnemyList.Items.Cast<EnemyEncyclopediaView.ListEntry>().ToArray();
            view.EnemyList.SelectedItem = rows.Single(x => x.Definition.Id=="ILL_GILL");
            Check(view.Portrait.Source!=null && view.PortraitButton.Visibility==Visibility.Visible,"Ill Gill");
            view.EnemyList.SelectedItem = rows.First(x => x.Definition.Id=="BARBA_RAY");
            Check(view.Portrait.Source!=null && view.PortraitButton.Visibility==Visibility.Visible,"Barba Ray");
            view.EnemyList.SelectedIndex = -1;
            Check(view.Portrait.Source==null && view.PortraitButton.Visibility==Visibility.Collapsed,"Stale portrait");
        });
        Run("Enemy portraits: Forest variants and rare Rappies follow difficulty", () =>
        {
            var view = new EnemyEncyclopediaView(EnemyCatalog.Load(Path.Combine(data,"enemies.json")));
            foreach (var difficulty in EnemyCatalog.Difficulties)
            {
                view.RestoreDisplay(new EnemyDisplaySettings(1,1,difficulty,"Offline"));
                var entries = view.EnemyList.Items.Cast<EnemyEncyclopediaView.ListEntry>().ToArray();
                foreach (var id in new[]{"RAG_RAPPY","AL_RAPPY","BOOMA","GOBOOMA","GIGOBOOMA","MOTHMANT","MONEST","HILDEBEAR","HILDEBLUE","BARBAROUS_WOLF","SAVAGE_WOLF","CHAOS_SORCERER"})
                {
                    view.EnemyList.SelectedItem = entries.Single(x => x.Definition.Id == id);
                    var bitmap = view.Portrait.Source as System.Windows.Media.Imaging.BitmapImage;
                    var expected = id + (difficulty=="Ultimate" ? "_U" : "") + ".png";
                    Check(bitmap!=null && Path.GetFileName(bitmap.UriSource.LocalPath)==expected, expected);
                }
            }
        });
        Run("Enemy portraits: every visible variant loads or explicitly has no artwork", () =>
        {
            var view = new EnemyEncyclopediaView(EnemyCatalog.Load(Path.Combine(data,"enemies.json")));
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (int episode in new[] {1,2})
            foreach (string difficulty in new[] {"Normal","Ultimate"})
            {
                view.RestoreDisplay(new EnemyDisplaySettings(1,episode,difficulty,"Offline"));
                foreach (var row in view.EnemyList.Items.Cast<EnemyEncyclopediaView.ListEntry>().ToArray())
                {
                    view.EnemyList.SelectedItem = row;
                    var id = row.Definition.Id;
                    bool missing = id is "VOL_OPT_CORE" or "VOL_OPT_AMP" or "VOL_OPT_MONITOR" or "DE_ROL_LE_MINE";
                    Check((view.Portrait.Source == null) == missing && (view.PortraitButton.Visibility == Visibility.Collapsed) == missing,id);
                    if (missing) continue;
                    var file = id + (row.Name != row.Definition.Name ? "_U" : "") + ".png";
                    var bitmap = view.Portrait.Source as System.Windows.Media.Imaging.BitmapImage ?? throw new InvalidOperationException(file);
                    Check(Path.GetFileName(bitmap.UriSource.LocalPath)==file,file);
                    seen.Add(file);
                }
            }
            Check(seen.Count==134,"Bestiary coverage");
        });
        Run("MAG: vector portrait and custom image controls",()=>{
            InTemporaryRoster(root => {
                var header=MagPortrait.Header("0200","Mag",root);
                var portrait=Find<Image>(header).Single();
                Check(portrait.Source is System.Windows.Media.Imaging.BitmapSource &&
                    portrait.ContextMenu?.Items.Count==1,"Bundled MAG portrait");
                Check(Find<WrapPanel>(header).Single().Visibility==Visibility.Collapsed,"Redundant MAG actions");
                var folder=System.IO.Path.Combine(root,"Illustrations","Mags");
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.Copy(System.IO.Path.Combine(AppContext.BaseDirectory,"Assets","Mags","0200.png"),System.IO.Path.Combine(folder,"0200.png"));
                var custom=MagPortrait.Header("0200","Mag",root);
                Check(Find<WrapPanel>(custom).Single().Visibility==Visibility.Visible &&
                    Find<Button>(custom).Count()==2,"Custom MAG actions");
                Check(MagPortrait.Icon("0201","Varuna",48,root).Source!=null,"Simulator icon");
            });
        });
        var items = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        Run("References: restore the initial shop after multiple links, including hidden categories", () =>
        {
            var shop = new ShopEncyclopediaView(data, items);
            shop.Shops.SelectedIndex = 1;
            shop.Category.SelectedIndex = 3;
            shop.Shops.SelectedIndex = 2;
            shop.Category.SelectedIndex = 1;
            shop.Shops.SelectedIndex = 0;
            shop.Difficulty.SelectedIndex = 3;
            shop.Section.SelectedIndex = 8;
            shop.Level.Text = "151";
            shop.Query.Text = "vulcan";
            shop.NavigateToOffer("030200", ShopKind.Disk);
            Check(shop.LinkedSearch.Visibility == Visibility.Visible && shop.Shops.SelectedIndex == 2 &&
                shop.Category.SelectedIndex == 2 && shop.Query.Text == "030200", "Shop disk context");
            shop.NavigateToOffer("000100", ShopKind.Weapon);
            shop.RefreshLanguage();
            Click(shop.LinkedSearch.Restore);
            Check(shop.LinkedSearch.Visibility == Visibility.Collapsed && shop.Shops.SelectedIndex == 0 &&
                shop.Difficulty.SelectedIndex == 3 && shop.Section.SelectedIndex == 8 &&
                shop.Level.Text == "151" && shop.OtherLevels.IsChecked == false &&
                shop.Query.Text == "vulcan" && shop.Results.Items.Count == 1 &&
                ((ShopEncyclopediaView.ShopRow)shop.Results.Items[0]).Id == "000804", "Lost original shop search");
            shop.Shops.SelectedIndex = 1;
            Check(shop.Category.SelectedIndex == 3, "Lost Units category");
            shop.Shops.SelectedIndex = 2;
            Check(shop.Category.SelectedIndex == 1, "Disk lookup overwrote the tools category");
        });
        Run("References: keep and reset release the previous shop search", () =>
        {
            var shop = new ShopEncyclopediaView(data, items);
            shop.NavigateToOffer("000804", ShopKind.Weapon);
            shop.Level.Text = "172";
            Click(shop.LinkedSearch.Keep);
            Check(shop.LinkedSearch.Visibility == Visibility.Collapsed && shop.Level.Text == "172", "Keep changed the level");
            shop.NavigateToOffer("030200", ShopKind.Disk);
            Click(shop.LinkedSearch.Restore);
            Check(shop.Level.Text == "172" && shop.Query.Text == "000804" && shop.OtherLevels.IsChecked == true,
                "Keep did not start a fresh history");
            shop.NavigateToOffer("030200", ShopKind.Disk);
            Click(shop.ResetSearch);
            Check(shop.LinkedSearch.Visibility == Visibility.Collapsed && shop.Query.Text == "" &&
                shop.OtherLevels.IsChecked == false && shop.Level.Text == "1", "Shop reset left stale state");
        });
        Run("References: restore the selected technique, source filters and level after a one-level disk", () =>
        {
            var tech = new TechniqueEncyclopediaView(TechniqueCatalog.Load(data));
            tech.FamilyFilter.SelectedIndex = 1;
            tech.ClassFilter.SelectedIndex = 9;
            tech.SearchBox.Text = "e";
            tech.TechniqueList.SelectedItem = tech.TechniqueList.Items.Cast<TechniqueEncyclopediaView.ListEntry>()
                .Single(x => x.Name == "Zonde");
            tech.EpisodeFilter.SelectedIndex = 1;
            tech.ModeFilter.SelectedIndex = 1;
            tech.LevelFilter.SelectedIndex = 28;
            tech.ChanceToggle.IsChecked = false;
            tech.NavigateToDisk("03020E");
            Check(tech.DetailName.Text == "Ryuker" && tech.LevelFilter.Items.Count == 2, "Single-level disk not selected");
            tech.ModeFilter.SelectedIndex = 0;
            tech.ChanceToggle.IsChecked = true;
            tech.RefreshLanguage();
            Click(tech.LinkedSearch.Restore);
            Check(tech.FamilyFilter.SelectedIndex == 1 && tech.ClassFilter.SelectedIndex == 9 &&
                tech.SearchBox.Text == "e" && tech.DetailName.Text == "Zonde" && tech.LevelFilter.SelectedIndex == 28 &&
                tech.ModeFilter.SelectedIndex == 1 && tech.EpisodeFilter.SelectedIndex == 1 &&
                tech.ChanceToggle.IsChecked == false, "Technique restore lost filters or selection");
            tech.SearchBox.Text = "zzzzzz";
            tech.NavigateToDisk("03020E");
            Click(tech.LinkedSearch.Restore);
            Check(tech.SearchBox.Text == "zzzzzz" && tech.TechniqueList.Items.Count == 0 &&
                tech.LevelFilter.SelectedIndex == 28, "Lost level on empty search");
            tech.NavigateToDisk("030200");
            Click(tech.ResetSearch);
            Check(tech.LinkedSearch.Visibility == Visibility.Collapsed && tech.SearchBox.Text == "" &&
                tech.LevelFilter.SelectedIndex == 0 && tech.ChanceToggle.IsChecked == true, "Technique reset");
        });
        Run("Simulator: missing GC power, manual input and RAmar cap",()=>{
            var tech=new TechniqueEncyclopediaView(TechniqueCatalog.Load(data));
            tech.BindSimulation([new PioneerPlanner.Models.Character{ClassName="RAmar",Level=132}],()=>EnemyCatalog.Load(Path.Combine(data,"enemies.json")));
            tech.SearchBox.Text="030200";
            tech.InfoTabs.SelectedIndex=3;
            tech.Caster.SelectedIndex=1;
            Check(tech.SimLevel.Items.Count==15,"RAmar cap");
            tech.Caster.SelectedIndex=0;
            tech.SimLevel.SelectedIndex=14;
            tech.SimMst.Text="1000";
            tech.SimResistance.Text="20";
            Click(tech.SimCalculate);
            Check(tech.SimResult.Text.Contains("289") && tech.SimNote.Text.Contains("Blue Burst") && tech.SimNote.Text.Contains("GameCube"),"Explicit estimated fallback");
            tech.SimResistance.Text="21";
            Check(tech.SimResult.Text is "Puissance de base requise" or "Base power required","Estimate invalidated");
            tech.SimResistance.Text="20";
            tech.SimPower.Text="500";
            Click(tech.SimCalculate);
            Check(tech.SimResult.Text.Contains("240") && !tech.SimResult.Text.Contains("Estim"),"Manual");
        });
        Run("Simulator: caster delta, manual mode, enemy data and level isolation",()=>{
            var tech=new TechniqueEncyclopediaView(TechniqueCatalog.Load(data));
            var character=new PioneerPlanner.Models.Character{ClassName="FOnewearl",Level=100};
            tech.BindSimulation([character],()=>EnemyCatalog.Load(Path.Combine(data,"enemies.json")));
            tech.SearchBox.Text="030200";
            tech.InfoTabs.SelectedIndex=3;
            tech.SimLevel.SelectedIndex=29;
            tech.SimMst.Text="1400";
            tech.SimResistance.Text="20";
            Check(tech.SimResult.Text.Contains("512"),"Manual Foie");
            tech.Caster.SelectedIndex=1;
            Check(tech.SimMst.Text=="0" && character.Level==100,"Profile delta");
            tech.SimEnemy.SelectedIndex=1;
            Check(tech.SimResistance.IsReadOnly,"Resistance editable");
            tech.SimEnemy.SelectedIndex=0;
            tech.Caster.SelectedIndex=0;
            Check(tech.SimMst.Text=="1400" && tech.SimResistance.Text=="20","Manual restore");
            tech.SimLevel.SelectedIndex=28;
            Check(tech.SimPower.Text=="" && tech.LevelFilter.SelectedIndex==0,"Stale Foie power");
            tech.SearchBox.Text="03020F";
            tech.SimLevel.SelectedIndex=29;
            tech.SimMst.Text="1000";
            Check(tech.SimResult.Text.Contains("695"),"Resta");
        });
        Run("Techniques: tabs, disk progression, exact equipment link and search restore",()=>
        {
            var guide=new TechniqueGuide(items,ShopCatalog.Load(data,id=>items.Find(id)?.Parameters));
            var tech=new TechniqueEncyclopediaView(TechniqueCatalog.Load(data),guide);
            tech.SearchBox.Text="030200";
            Check(tech.InfoTabs.Items.Count==4 && tech.Levels.Children.Count==31,"Foie progression");
            tech.LevelFilter.SelectedIndex=15;
            Check(tech.Levels.Children.Count==2,"Level filter");
            tech.InfoTabs.SelectedIndex=1;
            string? link=null; tech.ItemRequested+=id=>link=id;
            Click(tech.Gear.Children.OfType<Button>().Single(b=>Equals(b.Tag,"000A04")));
            Check(link=="000A04","Weapon link");
            tech.NavigateToDisk("03020E");
            Check(tech.Levels.Children.Count==2 && tech.InfoTabs.SelectedIndex==0,"Ryuker");
            Click(tech.LinkedSearch.Restore);
            Check(tech.InfoTabs.SelectedIndex==1 && tech.LevelFilter.SelectedIndex==15,"Restore");
            tech.InfoTabs.SelectedIndex=2;
            Check(tech.SourcesGrid.Children.Count>0,"Drops missing");
        });
        var table = new DropTableCatalog(items, EnemyCatalog.Load(Path.Combine(data, "enemies.json")));
        Run("Farm: goal list wraps, add picker starts empty and collection filters return intact", () =>
        {
            InTemporaryRoster(root =>
            {
                var view = new DropMatrixView(table, new FarmCollection(root));
                var goals = Find<FarmObjectivesView>(view).Single();
                var picker = Find<ComboBox>(goals).First();
                var add = Find<Button>(goals).Single(b => Equals(b.Content, Loc.T("Farm.PriorityAdd")));
                var filters = Find<WrapPanel>(view).First().Children.OfType<StackPanel>().ToArray();
                var zone = Find<ComboBox>(filters[2]).Single();
                zone.SelectedIndex = 1;
                view.ShowObjectives(true);
                Check(filters.Length == 4 && filters.All(x => x.Visibility == Visibility.Collapsed) &&
                    picker.SelectedIndex == -1 && !add.IsEnabled, "Inactive filters or misleading picker");
                picker.SelectedIndex = 0;
                Click(add);
                var list = Find<ListBox>(goals).Single();
                Check(goals.SelectedId == FarmObjectiveCatalog.Items(table, Loc.Language == "fr")[0].Item.Id &&
                    picker.SelectedIndex == -1 && !add.IsEnabled && list.ItemTemplate != null &&
                    ScrollViewer.GetHorizontalScrollBarVisibility(list) == ScrollBarVisibility.Disabled, "Goal list or picker");
                view.ShowObjectives(false);
                Check(filters.All(x => x.Visibility == Visibility.Visible) && zone.SelectedIndex == 1, "Collection filter lost");
            });
        });
        Run("Farm: empty Section ID can be cleared without changing the objective or its marks", () =>
        {
            InTemporaryRoster(root =>
            {
                var collection = new FarmCollection(root);
                var group = table.Rows.GroupBy(x => x.Item.Id).First(g => g.Select(x => x.Reference.SectionId).Distinct().Count() < 10);
                var missing = GameConstants.Sections.First(s => group.All(x => x.Reference.SectionId != s));
                collection.SetPriority(group.Key, true);
                var goals = new FarmObjectivesView(table, collection);
                var section = Find<ComboBox>(goals).Last();
                section.SelectedIndex = Array.IndexOf(GameConstants.Sections, missing) + 1;
                Check(goals.VisibleSources.Length == 0, "Expected no matching source");
                Click(Find<Button>(goals).Single(b => Equals(b.Content, Loc.T("Farm.AllSections"))));
                Check(goals.SelectedId == group.Key && section.SelectedIndex == 0 &&
                    goals.VisibleSources.Length == group.Count() && collection.IsPriority(group.Key) &&
                    !collection.IsOwned(group.Key), "Show all changed identity, membership or source count");
            });
        });
    }
}
