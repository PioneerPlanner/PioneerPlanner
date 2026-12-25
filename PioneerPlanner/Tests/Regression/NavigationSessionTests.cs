using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PioneerPlanner;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void NavigationSessionTests()
    {
        Run("Navigation: cancellation keeps the slot until the worker returns", () =>
        {
            var session = new ToolSession();
            var job = session.Begin(Calculation.Planner)!;
            session.Cancel();
            Check(job.IsCancellationRequested && session.Begin(Calculation.Optimizer) == null, "Overlapping work");
            session.Finish(job);
            var next = session.Begin(Calculation.Optimizer)!;
            session.Finish(job);
            Check(session.Running == Calculation.Optimizer && !next.IsCancellationRequested, "Late completion lost new work");
            session.Finish(next);
        });
        Run("Navigation: one notification per transition, including repeated clicks", () =>
        {
            var session = new ToolSession();
            var changes = new List<Calculation?>();
            void Record() => changes.Add(session.Running);
            session.Changed += Record;
            for (int i=0; i<10; i++)
            {
                var job = session.Begin(Calculation.Optimizer)!;
                Check(session.Begin(Calculation.Optimizer) == null, "Duplicate launch");
                session.Finish(job);
                session.Finish(job);
            }
            session.Changed -= Record;
            session.Finish(session.Begin(Calculation.Planner)!);
            Check(changes.SequenceEqual(Enumerable.Range(0,10).SelectMany(_ =>
                new Calculation?[] { Calculation.Optimizer, null })), "Duplicate or missing transition");
        });
        Run("Navigation: optimizer snapshot tracks identity, equipment and material changes", () =>
        {
            var c = new Character { Name="Twin", UnitIds=["010300","","",""] };
            var p = OptimizerSetup.FromCharacter(c);
            bool Matches() => OptimizerComparison.SameProfile(p,OptimizerSetup.FromCharacter(c));
            c.TargetBuild = "independent";
            Check(Matches(), "Goal-only change invalidated a result");
            c.UnitIds[0]="";
            Check(!Matches(), "Changed Unit missed");
            c.UnitIds[0]="010300"; c.PowerMaterials++;
            Check(!Matches(), "Materials missed");
            c.PowerMaterials--; c.MagPow++;
            Check(!Matches(), "MAG missed");
            c.MagPow--; c.Id=Guid.NewGuid();
            Check(!Matches(), "Namesakes conflated");
        });
        Run("Navigation: isolated character round trip, legacy defaults and independent goals", () =>
        {
            InTemporaryRoster(folder =>
            {
                var id = Guid.NewGuid();
                var path = Path.Combine(folder,"characters.json");
                File.WriteAllText(path, "[{\"Id\":\""+id+"\",\"Name\":\"Test\",\"Level\":124}]");
                var service = new CharacterService(folder);
                var c = service.LoadCharacters().Single();
                Check(c.Id==id && c.TargetBuild==null && c.UnitIds.Length==4, "Legacy defaults");
                c.PowerMaterials=87; c.MagPow=120; c.TargetBuild="opaque"; c.UnitIds[1]="010300";
                service.UpdateCharacter(c);
                service.AddCharacter(new Character { Name=c.Name });
                var fresh = new CharacterService(folder).LoadCharacters().Single(x=>x.Id==id);
                Check(fresh.PowerMaterials==87 && fresh.MagPow==120 && fresh.TargetBuild=="opaque" &&
                      fresh.UnitIds[1]=="010300" && !File.Exists(path+".tmp"), "Reload lost data");
            });
        });
        Run("Navigation: bilingual prompts, cancellation and formatted labels", () =>
        {
            foreach (var suffix in "Sheet Back Busy Work Plan Sim Draft Exit Reset Language Deferred Snapshot Stale".Split(' '))
            {
                string key="Nav."+suffix;
                string fr=Loc.T(key,true), en=Loc.T(key,false);
                Check(fr!=key && en!=key && fr!=en && fr.Length>0 && en.Length>0,key);
                if (suffix is "Sheet" or "Work" or "Snapshot")
                    Check(new[]{fr,en}.All(s=>string.Format(s,"Test42").Contains("Test42")),key);
            }
        });
        Run("Navigation: loaded WPF shell, drafts, optimizer result, MAG tabs, preview, language and resize", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                try { InTemporaryRoster(ExerciseShell); }
                catch (Exception ex) { failure = ex; }
            };
            exercise();
            if (failure != null) throw new InvalidOperationException("Shell integration", failure);
        });
    }

    private static void InTemporaryRoster(Action<string> test)
    {
        string folder=Directory.CreateTempSubdirectory("PioneerPlanner-tests-").FullName;
        try { test(folder); }
        finally { Directory.Delete(folder,true); }
    }

    private static void ExerciseShell(string folder)
    {
        // Reuse the runner-owned application on its STA.
        var app = Application.Current ?? throw new InvalidOperationException("Regression application not initialized");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static T Field<T>(object instance,string name) =>
            (T)instance.GetType().GetField(name,flags)!.GetValue(instance)!;
        static void Call(object instance,string method,params object[] args) =>
            instance.GetType().GetMethod(method,flags)!.Invoke(instance,args);
        static void Language(string lang) => typeof(Loc).GetMethod("Apply",BindingFlags.Static|BindingFlags.NonPublic)!
            .Invoke(null,[lang]);
        static void PumpUntil(Func<bool> done)
        {
            var limit=System.Diagnostics.Stopwatch.StartNew();
            while (!done() && limit.Elapsed < TimeSpan.FromSeconds(60))
            {
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
                Thread.Sleep(5);
            }
            Check(done(),"Dispatcher timeout");
        }
        // Check the actual shared WPF template, not a separately constructed mock.
        static void VerifyIntegratedTabs(TabControl strip, int count, bool headersOnly)
        {
            Check(strip.Items.Count == count && strip.SelectedIndex >= 0 && strip.SelectedIndex < count,
                "Missing tabs or invalid selection");
            strip.ApplyTemplate();
            strip.UpdateLayout();
            Check((strip.Template.FindName("PART_SelectedContentHost", strip) is ContentPresenter) == !headersOnly,
                "Wrong integrated tab content host");
            for (int i = 0; i < count; i++)
            {
                var tab = (TabItem)strip.Items[i];
                tab.ApplyTemplate();
                var border = tab.Template.FindName("TabShell", tab) as Border;
                Check(border != null, "Missing shared tab template");
                bool selected = i == strip.SelectedIndex;
                Check(tab.IsSelected == selected, "Tab selection mismatch");
                var expected = selected ? new CornerRadius(8, 8, 0, 0) : new CornerRadius(8);
                Check(border!.CornerRadius.Equals(expected), "Wrong tab corner radius");
                Check(border.BorderThickness.Equals(selected ? new Thickness(1, 1, 1, 0) : new Thickness(1)),
                    "Wrong tab border thickness");
                Check(tab.MinHeight >= 36, "Tab target too small");
            }
        }
        static void VerifySearchField(TextBox field, Style expectedStyle)
        {
            Check(ReferenceEquals(field.Style, expectedStyle), "Search field does not use shared theme");
            Check(field.IsVisible, "Search field must be shown before testing its template: " + field.Name);
            field.ApplyTemplate();
            field.UpdateLayout();
            var host = field.Template.FindName("PART_ContentHost", field) as ScrollViewer;
            Check(host != null, "Missing search PART_ContentHost: " + field.Name);
            Check(host!.VerticalAlignment == VerticalAlignment.Center, "Search content not centered: " + field.Name);
            Check(field.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled &&
                field.HorizontalScrollBarVisibility == ScrollBarVisibility.Hidden &&
                host.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled &&
                host.HorizontalScrollBarVisibility == ScrollBarVisibility.Hidden,
                "Search scrollbar configuration: " + field.Name + " (" + host.VerticalScrollBarVisibility + "/" + host.HorizontalScrollBarVisibility + ")");
            Check(host.ActualHeight > 0 && host.ActualWidth > 0, "Search content host has no layout: " + field.Name);
            Check(field.Foreground is System.Windows.Media.SolidColorBrush fg &&
                fg.Color == System.Windows.Media.Color.FromRgb(234, 244, 255), "Search text contrast changed");
        }
        static void VerifySearchTextLayout(TextBox field)
        {
            field.UpdateLayout();
            var first = field.GetRectFromCharacterIndex(0);
            Check(field.Text.Length > 0 && !first.IsEmpty && first.Height > 0 &&
                first.Top >= -1 && first.Bottom <= field.ActualHeight + 1,
                "Search text has no visible line rectangle: " + field.Name);
        }
        Language("en");
        var service=new CharacterService(folder);
        service.AddCharacter(new Character { Name="A", ClassName="RAmar", Level=124,
            SectionId="Yellowboze", MagDef=5, MagPow=120, MagDex=60, MagMind=15 });
        service.AddCharacter(new Character { Name="B" });
        var layoutPreferences = new EncyclopediaLayoutPreferences(folder);
        var windowPreferences = new WindowPlacementPreferences(folder);
        var displayPreferences = new DisplayPreferences(folder);
        var shell=new MainWindow(service, layoutPreferences, windowPreferences, displayPreferences) { ShowInTaskbar=false, ShowActivated=false };
        void Click(string name) => ((Button)shell.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var session=Field<ToolSession>(shell,"_session");
        try
        {
            shell.Show();
            var searchStyle = (Style)app.Resources["PioneerSearchField"];
            // The new page is read-only and uses the same temporary profile as the other shell checks.
            Click("ShopsNav");
            var shops = (ShopEncyclopediaView)shell.ShopsHost.Content;
            var shopTabs = (TabControl)shops.FindName("Shops");
            var shopSearch = (TextBox)shops.FindName("Query");
            var shopLevel = (TextBox)shops.FindName("Level");
            var shopResults = (ItemsControl)shops.FindName("Results");
            var shopCategory = (ComboBox)shops.FindName("Category");
            var shopDifficulty = (ComboBox)shops.FindName("Difficulty");
            var shopSection = (ComboBox)shops.FindName("Section");
            double originalWidth = shell.Width, originalHeight = shell.Height;
            shell.Width = 950; shell.Height = 600;
            shell.UpdateLayout();
            VerifyIntegratedTabs(shopTabs, 3, true);
            VerifySearchField(shopSearch, searchStyle);
            Check(shopResults.Items.Count == 5 && shopDifficulty.IsVisible && shopSection.IsVisible,
                "Initial shop assortment or filters");
            shopDifficulty.SelectedIndex = 3;
            shopSection.SelectedIndex = 8;
            shopLevel.Text = "151";
            shopSearch.Text = "vulcan";
            shell.UpdateLayout();
            VerifySearchTextLayout(shopSearch);
            Check(shopResults.Items.Count == 1 && ((ShopEncyclopediaView.ShopRow)shopResults.Items[0]).Id == "000804",
                "Shop text search or level 151 failed");
            shopLevel.Text = "150";
            Check(shopResults.Items.Count == 0, "Vulcan shown before its first tier");
            ((CheckBox)shops.FindName("OtherLevels")).IsChecked = true;
            Check(shopResults.Items.Count == 1 && !((ShopEncyclopediaView.ShopRow)shopResults.Items[0]).Active,
                "Cross-level search did not mark inactive offer");
            ((CheckBox)shops.FindName("OtherLevels")).IsChecked = false;
            shopTabs.SelectedIndex = 1;
            shopCategory.SelectedIndex = 3;
            shopLevel.Text = "10";
            shell.UpdateLayout();
            Check(!shopSection.IsVisible && !shopDifficulty.IsVisible && shopResults.Items.Count == 0, "Units filters");
            shopLevel.Text = "11";
            Check(shopResults.Items.Count == 11, "First Unit assortment");
            shopTabs.SelectedIndex = 2;
            shopCategory.SelectedIndex = 2;
            shopSearch.Text = "030200";
            shopLevel.Text = "201";
            Check(shopResults.Items.Count == 0 && ((TextBlock)shops.FindName("LevelError")).IsVisible, "Invalid level");
            shopLevel.Text = "61";
            Language("fr"); shops.RefreshLanguage(); shell.UpdateLayout();
            Check(shopResults.Items.Count == 1 && shopCategory.SelectedIndex == 2 && shopSearch.Text == "030200"
                && ((ShopEncyclopediaView.ShopRow)shopResults.Items[0]).Detail.Contains("5–14"), "Shop language or disk range");
            Language("en"); shops.RefreshLanguage();
            Click("HomeNav"); Click("ShopsNav"); shell.UpdateLayout();
            Check(shell.ShopsHost.Content == shops && shopLevel.Text == "61" && shopTabs.SelectedIndex == 2,
                "Shop page lost its state");
            shell.Width = originalWidth; shell.Height = originalHeight;
            Click("CharactersNav"); // The roster is collapsed on the initial Home page.
            shell.UpdateLayout();
            var rosterSearch = (TextBox)shell.FindName("CharacterSearch");
            VerifySearchField(rosterSearch, searchStyle);
            rosterSearch.Text = "A";
            shell.UpdateLayout();
            VerifySearchTextLayout(rosterSearch);
            rosterSearch.Clear();
            shell.UpdateLayout();
            Call(shell,"OpenSheet",shell.Roster[0]);
            var first=Field<CharacterSheetView>(shell,"_sheet");
            Field<TabControl>(first,"tabs").SelectedIndex=1;
            shell.UpdateLayout();
            VerifyIntegratedTabs(Field<TabControl>(first,"tabs"),4,false);
            Field<TextBox[]>(first,"materialFields")[0].Text="87";
            // Exercise the real selected-content host at both viewport sizes.
            // Resizing and tab switches must keep the original controls and draft.
            var sheetTabs = Field<TabControl>(first,"tabs");
            var draftField = Field<TextBox[]>(first,"materialFields")[0];
            void VerifySheetViewport()
            {
                for (int i = 0; i < sheetTabs.Items.Count; i++)
                {
                    sheetTabs.SelectedIndex = i;
                    shell.UpdateLayout();
                    var tab = (TabItem)sheetTabs.Items[i];
                    var host = (ContentPresenter)sheetTabs.Template.FindName("PART_SelectedContentHost",sheetTabs);
                    var frame = (Border)System.Windows.Media.VisualTreeHelper.GetParent(host);
                    var dock = (DockPanel)tab.Content;
                    Check(tab.HorizontalContentAlignment == HorizontalAlignment.Stretch &&
                        tab.VerticalContentAlignment == VerticalAlignment.Stretch &&
                        host.HorizontalAlignment == HorizontalAlignment.Stretch && host.VerticalAlignment == VerticalAlignment.Stretch,
                        "Sheet tab content not stretched");
                    Check(dock.ActualWidth > 0 && dock.ActualHeight > 0 &&
                        Math.Abs(dock.ActualWidth - (frame.ActualWidth - frame.BorderThickness.Left - frame.BorderThickness.Right)) < 3 &&
                        Math.Abs(dock.ActualHeight - (frame.ActualHeight - frame.BorderThickness.Top - frame.BorderThickness.Bottom)) < 3,
                        "Sheet does not fill the tab viewport");
                    var scrollView = (ScrollViewer)dock.Children[dock.Children.Count-1];
                    var body = (StackPanel)scrollView.Content;
                    Check(scrollView.ViewportWidth > 0 && Math.Abs(body.ActualWidth + body.Margin.Left + body.Margin.Right - scrollView.ViewportWidth) < 3,
                        "Sheet body does not fill the scroll viewport");
                    if (i == 1)
                    {
                        var materialsGrid = body.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();
                        Check(materialsGrid.Columns == (body.ActualWidth >= 1250 ? 3 : 2), "Material columns not responsive");
                    }
                }
            }
            double previousWidth = shell.Width, previousHeight = shell.Height;
            shell.Width = 1700; shell.Height = 900; VerifySheetViewport();
            foreach (var size in new[] { InterfaceSize.Comfort, InterfaceSize.Compact, InterfaceSize.Standard })
            {
                Check(shell.TryApplySize(size) && displayPreferences.LoadSize() == size, "Could not change display size");
                VerifySheetViewport();
                Check(ReferenceEquals(draftField,Field<TextBox[]>(first,"materialFields")[0]) &&
                    draftField.Text == "87" && first.HasDraft, "Display size discarded the material draft");
            }
            shell.Width = 950; shell.Height = 600; VerifySheetViewport();
            shell.Width = previousWidth; shell.Height = previousHeight;
            sheetTabs.SelectedIndex = 1; shell.UpdateLayout();
            Check(ReferenceEquals(draftField,Field<TextBox[]>(first,"materialFields")[0]) && draftField.Text == "87" && first.HasDraft,
                "Sheet resize discarded draft");
            Call(shell,"OpenSheet",shell.Roster[1]);
            Check(!Field<CharacterSheetView>(shell,"_sheet").HasDraft,"Draft shared across characters");
            Call(shell,"OpenSheet",shell.Roster[0]);
            Check(first.HasDraft && ReferenceEquals(first,Field<CharacterSheetView>(shell,"_sheet")),"Lost sheet");
            Click("OptimizerNav");
            var optimizer=Field<OptimizerView>(shell,"_optimizer");
            static string? ChoiceId(object item) => item.GetType().GetProperty("Id")!.GetValue(item) as string;
            var optimizerUnits = Field<ComboBox[]>(optimizer,"_slots")[0].Items.Cast<object>()
                .Select(ChoiceId).Where(id => id != null).ToArray();
            foreach (var slot in Field<ComboBox[]>(first,"unitBoxes"))
            {
                Check(slot.Items.Cast<object>().Select(ChoiceId).SequenceEqual(optimizerUnits),
                    "Character sheet units differ from optimizer order");
                Check(Equals(slot.SelectedValue, ""), "Unit sorting changed free slot selection");
            }
            Field<ComboBox>(optimizer,"_source").SelectedIndex=1;
            Field<CheckBox>(optimizer,"_keepMag").IsChecked=true;
            foreach (var slot in Field<ComboBox[]>(optimizer,"_slots")) slot.SelectedIndex=1;
            Field<TextBox>(optimizer,"_target").Text="175";
            var setupHelp=Field<Expander>(optimizer,"_setupHelp");
            var constraints=Field<OptimizerConstraints>(optimizer,"_constraints");
            Check(!setupHelp.IsExpanded && setupHelp.Content is StackPanel,"Setup help must start collapsed and remain available");
            setupHelp.IsExpanded=true;
            Check(constraints!=null && ReferenceEquals(constraints,Field<OptimizerConstraints>(optimizer,"_constraints")) &&
                Field<TextBox>(optimizer,"_target").Text=="175","Opening help changed configuration");
            setupHelp.IsExpanded=false;
            int transitions=0;
            session.Changed+=()=>transitions++;
            // Run within a dispatcher callback so await resumes on this STA.
            shell.Dispatcher.Invoke(DispatcherPriority.Normal,new Action(() =>
            {
                Field<Button>(optimizer,"_optimize").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Click("HomeNav");
            }));
            PumpUntil(()=>session.Running==null);
            Check(shell.HomeOptimizerHint.Text.Contains("RAmar"),"Home did not reflect the finished optimizer result");
            var result=Field<ComparedBuild>(optimizer,"_lastBuild");
            Check(result!=null && transitions==2,"Optimization did not complete exactly once");
            var changed=service.LoadCharacters()[0]; changed.Level++; service.UpdateCharacter(changed);
            shell.RefreshCharacters();
            Check(Field<TextBlock>(optimizer,"snapshotHint").Visibility==Visibility.Visible,"Stale result unmarked");
            Check(shell.HomeOptimizerHint.Text == Loc.T("Home.Stale"),"Home retained a stale build summary");
            Click("MagsNav");
            var mags=Field<MagWorkspace>(shell,"_mags");
            var tabs=Field<TabControl>(mags,"navigation");
            shell.UpdateLayout();
            VerifyIntegratedTabs(tabs,3,true);
            VerifySearchField(Field<TextBox>(mags,"search"), searchStyle);
            Field<TextBox>(mags,"search").Text="Sato";
            shell.UpdateLayout();
            VerifySearchTextLayout(Field<TextBox>(mags,"search"));
            tabs.SelectedIndex=1;
            var simulator=Field<MagSimulatorWindow>(mags,"simulator");
            var cards=Field<System.Windows.Controls.Primitives.UniformGrid>(simulator,"statCards");
            var numbers=Field<TextBlock[]>(simulator,"statNumbers");
            var bars=Field<ProgressBar[]>(simulator,"statBars");
            Check(cards.Rows==2 && cards.Columns==2 && cards.Children.Count==4,"Simulator stat grid layout");
            for(int i=0;i<4;i++)
            {
                Check(cards.Children[i] is Border card && card.Child is StackPanel content &&
                    content.Children.Contains(numbers[i]) && content.Children.Contains(bars[i]),"Simulator stat controls lost or reordered");
            }
            var form=Field<ComboBox>(simulator,"form");
            form.SelectedIndex=1;
            tabs.SelectedIndex=2;
            var planner=Field<MagPlannerView>(mags,"planner");
            shell.UpdateLayout();
            PumpUntil(()=>planner.IsLoaded);
            int unloaded=0;
            planner.Unloaded+=(_,_)=>unloaded++;
            // The token must survive leaving both the MAG tab and the main page.
            shell.Dispatcher.Invoke(DispatcherPriority.Normal,new Action(() =>
            {
                planner.PrepareOptimizerRoute("RAmar","Yellowboze",[5,120,60,15]);
                planner.StartOptimizerRoute();
                Check(session.Running==Calculation.Planner,"Route did not start");
                tabs.SelectedIndex=1;
                Click("HomeNav");
                Check(shell.HomePlannerHint.Text == Loc.T("Home.Running"),"Home lost the active MAG calculation");
                var job=Field<CancellationTokenSource>(planner,"cts");
                Check(!job.IsCancellationRequested,"Navigation cancelled route");
                Click("RunningNav");
                Check(tabs.SelectedIndex==2 && planner.IsVisible,"Running shortcut lost route");
                session.Cancel();
            }));
            PumpUntil(()=>session.Running==null);
            Check(transitions==4 && Field<Button>(planner,"run").IsEnabled,"Planner cancellation or event duplication");
            for(int i=0;i<5;i++)
            {
                Click("SheetNav"); Click("OptimizerNav"); Click("CharactersNav"); Click("MagsNav");
                tabs.SelectedIndex=0; tabs.SelectedIndex=1; tabs.SelectedIndex=2;
            }
            Click("OptimizerNav");
            shell.Width=950; shell.Height=600; shell.UpdateLayout();
            var scroll=Field<ScrollViewer>(optimizer,"_previewScroll");
            scroll.ScrollToVerticalOffset(80);
            shell.UpdateLayout();
            double offset=scroll.VerticalOffset;
            Click("HomeNav"); Click("OptimizerNav"); shell.UpdateLayout();
            Check(Math.Abs(scroll.VerticalOffset-offset)<1,"Lost projection scroll position");
            Click("MagsNav");
            shell.Width=950; shell.Height=600; shell.UpdateLayout();
            Check(planner.IsLoaded && planner.ActualWidth>0 && shell.MagsNav.IsVisible,"Small layout");
            VerifyIntegratedTabs(tabs,3,true);
            shell.Width=1440; shell.Height=900; shell.UpdateLayout();
            Check(unloaded==0 && form.SelectedIndex==1 && Field<TextBox>(mags,"search").Text=="Sato","MAG state");
            Check(shell.ToolsHost.Children.Count==4 && ReferenceEquals(result,Field<ComparedBuild>(optimizer,"_lastBuild")) &&
                Field<TextBox>(optimizer,"_target").Text=="175","Duplicated views or discarded result");
            Click("ItemsNav");
            var items=(ItemEncyclopediaView)shell.ItemsHost.Content;
            var query=(TextBox)items.FindName("Query");
            shell.UpdateLayout();
            VerifySearchField(query, searchStyle);
            query.Text="004500";
            shell.UpdateLayout();
            VerifySearchTextLayout(query);
            var reference=Field<EncyclopediaCatalog>(shell,"_itemCatalog").Drops.ForItem("004500").First(x=>x.IsEnemySource);
            Call(shell,"OpenEnemyReference",reference);
            var preview=Field<EncyclopediaPreviewWindow>(shell,"_referencePreview");
            Call(shell,"OpenItemReference",reference);
            Check(shell.IsEnabled && preview.IsVisible && ReferenceEquals(preview,Field<EncyclopediaPreviewWindow>(shell,"_referencePreview"))
                && query.Text=="004500","Modeless preview changed origin");
            preview.Close();
            Check(Field<object?>(shell,"_referencePreview")==null,"Closed preview retained");
            // Reset preferences without discarding the active query, draft or calculator result.
            Check(layoutPreferences.Save(false,[2,3,5]) &&
                windowPreferences.Save(new SavedWindowPlacement(10,20,1280,800,true)) &&
                displayPreferences.SaveMags(new MagDisplaySettings(1,2)), "Could not seed shell preferences");
            var resetJob = session.Begin(Calculation.Planner)!;
            Check(resetJob != null && shell.ResetInterfacePreferences() && !resetJob.IsCancellationRequested &&
                session.Running==Calculation.Planner && query.Text=="004500" && first.HasDraft &&
                ReferenceEquals(result,Field<ComparedBuild>(optimizer,"_lastBuild")), "Interface reset changed live session");
            session.Finish(resetJob!);
            Click("DropsNav");
            Check(!shell.TryApplySize(InterfaceSize.Compact) && displayPreferences.LoadSize() == InterfaceSize.Standard,
                "Pending interface reset did not protect display size");
            var farm = (DropTableWorkspace)shell.DropsHost.Content;
            var farmTabs = (TabControl)farm.Content;
            shell.UpdateLayout();
            VerifyIntegratedTabs(farmTabs,2,false);
            foreach (TabItem tab in farmTabs.Items)
                Check(tab.ActualWidth >= 159 && tab.ActualHeight >= 41, "Farm tab is too small");
            farmTabs.SelectedIndex = 1;
            shell.UpdateLayout();
            VerifyIntegratedTabs(farmTabs,2,false);
            var activeFarmTab = (TabItem)farmTabs.SelectedItem;
            var activeFarmBorder = (Border)activeFarmTab.Template.FindName("TabShell", activeFarmTab);
            Check(activeFarmBorder.BorderBrush.ToString() == "#FF63D8F0", "Farm selected tab lacks cyan border");
            farmTabs.SelectedIndex = 0;
            Click("SheetNav");
            Language("fr"); shell.ResetTools(false);
            var translated=Field<CharacterSheetView>(shell,"_sheet");
            var translatedTabs=Field<TabControl>(translated,"tabs");
            shell.UpdateLayout();
            VerifyIntegratedTabs(translatedTabs,4,false);
            Check(translated.HasDraft && Field<TextBox[]>(translated,"materialFields")[0].Text=="87" &&
                translatedTabs.SelectedIndex==1 && Equals(((TabItem)translatedTabs.Items[1]).Header,Loc.T("L062",true)),
                "Translation lost sheet edits or tab");
            shell.ResetTools(true);
            Check(!shell.HasTools && shell.SheetNav.Visibility==Visibility.Collapsed &&
                service.LoadCharacters()[0].PowerMaterials==0,"Reset retained a stale sheet or wrote a draft");
        }
        finally
        {
            session.Cancel();
            shell.ResetTools(true);
            shell.Close();
        }
        Check(layoutPreferences.Load(false)==null && layoutPreferences.Load(true)==null &&
            windowPreferences.Load()==null && displayPreferences.LoadItems()==null &&
            displayPreferences.LoadEnemies()==null && displayPreferences.LoadMags()==null,
            "Closing restored preferences after interface reset");
    }
}
