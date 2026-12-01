using static PioneerPlanner.Services.GameConstants;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
namespace PioneerPlanner.Views;
public sealed class MagEncyclopediaWindow : Window
{

    private static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    private sealed record Entry(string Id,string Name,JsonElement Parameters);
    private MagSimulatorWindow? simulator; private MagPlannerView? planner; private TabControl? navigation;
    private readonly List<Entry> entries = new();
    private readonly JsonElement tables;
    private readonly JsonElement catalog;
    private readonly ListBox list = new() { DisplayMemberPath="Name", Background=B("#142234"), Foreground=Brushes.White, BorderThickness=new Thickness(0) };
    private readonly TextBox search = new();
    private readonly ComboBox filter = new();
    private readonly ComboBox stageFilter = new();
    private readonly ComboBox grouping = new();
    private static int Stage(Entry e) { int n=Convert.ToInt32(e.Id.Substring(2),16); return MagCells.IsCellForm(n)?5:n==0?0:n is 1 or 13 or 25?1:n is 2 or 3 or 4 or 11 or 14 or 15 or 20 or 26 or 27?2:n<39?3:n>=FirstRareForm&&n<=LastRareForm?4:5; }
    private static string StageName(int n)=>n switch {0=>Loc.T("Mag.InitialMag"),1=>Loc.T("Mag.Level10"),2=>Loc.T("Mag.Level35"),3=>Loc.T("Mag.Level50"),4=>Loc.T("Mag.EpisodeIIRare"),_=>Loc.T("Mag.SpecialCells")};
    private static int Feed(Entry e)=>e.Parameters.GetProperty("FeedTable").GetInt32();
    private static string TableName(int n)=>Loc.T("Mag.FeedingTable")+(n+1);
    private readonly StackPanel detail = new();
    private int detailTabIndex;
    private readonly TextBlock count = new() { Foreground=Brushes.White };
    private static JsonElement Load(string name) { using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data",name))); return doc.RootElement.Clone(); }
    private static string NameOf(JsonElement item) { var n=item.GetProperty("name"); return n.GetProperty(Loc.Language).GetString() ?? n.GetProperty("en").GetString() ?? "????"; }
    public MagEncyclopediaWindow()
    {
        catalog=Load("items_catalog.json").GetProperty("items"); tables=Load("items.json").GetProperty("MagFeedResults");
        foreach(var p in catalog.EnumerateObject()) if(p.Value.GetProperty("category").GetString()=="mag" && NameOf(p.Value)!="????") entries.Add(new(p.Name,NameOf(p.Value),p.Value.GetProperty("parameters")));
        Title=Loc.T("Mag.MagEncyclopedia"); Width=1060; Height=740; MinWidth=1000; MinHeight=720; WindowStartupLocation=WindowStartupLocation.CenterOwner; Background=B("#0B1220"); Foreground=Brushes.White;
        var tabs=new TabControl{Background=B("#0B1220"),BorderBrush=B("#0B1220")}; Content=tabs; navigation=tabs; var root=new DockPanel { Background=B("#0B1220") }; var frame=new Border{Background=B("#0B1220"),Padding=new Thickness(18),Child=root}; tabs.Items.Add(new TabItem{Header=Loc.T("Mag.Encyclopedia"),Content=frame}); tabs.Items.Add(new TabItem{Header=Loc.T("Mag.FeedingSimulator"),Content=simulator=new MagSimulatorWindow(catalog,tables,0)}); tabs.Items.Add(new TabItem{Header=Loc.T("Mag.Planner"),Content=planner=new MagPlannerView(catalog,tables)});
        var header=new StackPanel { Margin=new Thickness(0,0,0,8) }; DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
        header.Children.Add(Text(Title,23)); header.Children.Add(Text("PHANTASY STAR ONLINE • EPISODE I & II • GAMECUBE",12));
        var left=new StackPanel { Width=240, Margin=new Thickness(0,0,20,0) }; DockPanel.SetDock(left,Dock.Left); root.Children.Add(left);
        left.Children.Add(Text(Loc.T("Mag.SearchForAMag"),13)); search.MinHeight=30; left.Children.Add(search);
        var filters=new Grid(); filters.ColumnDefinitions.Add(new ColumnDefinition()); filters.ColumnDefinitions.Add(new ColumnDefinition()); left.Children.Add(filters);
        filter.Items.Add(Loc.T("Mag.AllFeedingTables")); for(int i=0;i<tables.GetArrayLength();i++) filter.Items.Add(Loc.T("Mag.Table")+(i+1)); filter.SelectedIndex=0; filter.Margin=new Thickness(0,8,0,8); filter.Margin=new Thickness(0,6,3,6); filters.Children.Add(filter);
        stageFilter.Items.Add(Loc.T("Mag.AllStages")); for(int i=0;i<6;i++)stageFilter.Items.Add(StageName(i)); stageFilter.SelectedIndex=0; stageFilter.Margin=new Thickness(0,0,0,8); stageFilter.Margin=new Thickness(3,6,0,6); Grid.SetColumn(stageFilter,1); filters.Children.Add(stageFilter);
        grouping.Items.Add(Loc.T("Mag.GroupByEvolution")); grouping.Items.Add(Loc.T("Mag.GroupByFeedingTable")); grouping.Items.Add(Loc.T("Mag.AlphabeticalOrder")); grouping.SelectedIndex=0; grouping.Margin=new Thickness(0,0,0,8); left.Children.Add(grouping); left.Children.Add(count);
        var leftDock=new DockPanel(); root.Children.Remove(left); DockPanel.SetDock(leftDock,Dock.Left); leftDock.Width=260; leftDock.Margin=new Thickness(0,0,20,0); root.Children.Add(leftDock); left.Width=double.NaN; left.Margin=new Thickness(0); DockPanel.SetDock(left,Dock.Top); leftDock.Children.Add(left); leftDock.Children.Add(list);
        root.Children.Add(new ScrollViewer { Content=detail, VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        search.TextChanged+=(_,_)=>Refresh(); filter.SelectionChanged+=(_,_)=>Refresh(); stageFilter.SelectionChanged+=(_,_)=>Refresh(); grouping.SelectionChanged+=(_,_)=>Refresh(); list.SelectionChanged+=(_,_)=>ShowEntry(); Refresh();
    }
    internal void PrepareOptimizerRoute(string className, string sectionId, int[] goal, int? form = null, bool allowTransfers = true)
    {
        if (planner == null || navigation == null) throw new InvalidOperationException(Loc.T("L067"));
        planner.PrepareOptimizerRoute(className, sectionId, goal, form, allowTransfers);
        navigation.SelectedIndex = 2;
        // Start after the selected tab has been rendered, so progress and cancellation are visible.
        EventHandler? start = null;
        start = (_, _) => { ContentRendered -= start; planner.StartOptimizerRoute(); };
        ContentRendered += start;
    }
    private static TextBlock Text(string s,double size=15) => new() { Text=s, FontSize=size, Foreground=Brushes.White, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,3,0,7) };
    private void Refresh()
    {
        var old=(list.SelectedItem as Entry)?.Id;
        var rows=entries.Where(x=>x.Name.Contains(search.Text,StringComparison.OrdinalIgnoreCase)&&(filter.SelectedIndex<=0||Feed(x)==filter.SelectedIndex-1)&&(stageFilter.SelectedIndex<=0||Stage(x)==stageFilter.SelectedIndex-1)).OrderBy(x=>grouping.SelectedIndex==2?0:grouping.SelectedIndex==1?Feed(x):Stage(x)).ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        list.ItemsSource=rows;
        var view=System.Windows.Data.CollectionViewSource.GetDefaultView(rows);
        if(grouping.SelectedIndex!=2) view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(null,new GroupConverter(grouping.SelectedIndex==1)));
        list.GroupStyle.Clear();
        var expander=new FrameworkElementFactory(typeof(Expander)); expander.SetBinding(Expander.IsExpandedProperty,new System.Windows.Data.Binding("Name"){Mode=System.Windows.Data.BindingMode.OneWay,Converter=new GroupOpenConverter(!string.IsNullOrWhiteSpace(search.Text)||filter.SelectedIndex>0||stageFilter.SelectedIndex>0,grouping.SelectedIndex==1)}); expander.SetValue(Control.ForegroundProperty,B("#54D5EC")); expander.SetBinding(HeaderedContentControl.HeaderProperty,new System.Windows.Data.Binding("Name"){Mode=System.Windows.Data.BindingMode.OneWay}); expander.SetValue(FrameworkElement.MarginProperty,new Thickness(3,5,3,3)); expander.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        var groupStyle=new GroupStyle{ContainerStyle=new Style(typeof(GroupItem))}; groupStyle.ContainerStyle.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(GroupItem)){VisualTree=expander})); list.GroupStyle.Add(groupStyle);
        var itemStyle=new Style(typeof(ListBoxItem)); itemStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,5,8,5))); itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch)); list.ItemContainerStyle=itemStyle;
        count.Text=$"{rows.Count} / {entries.Count}"; list.SelectedItem=rows.FirstOrDefault(x=>x.Id==old)??rows.FirstOrDefault(x=>x.Id=="0200")??rows.FirstOrDefault(); if(rows.Count==0) detail.Children.Clear();
    }
    private sealed class GroupOpenConverter(bool filtered,bool byTable):System.Windows.Data.IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>filtered||Equals(value,byTable?TableName(0):StageName(0));
        public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>System.Windows.Data.Binding.DoNothing;
    }
    private sealed class GroupConverter(bool byTable):System.Windows.Data.IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>value is Entry e?(byTable?TableName(Feed(e)):StageName(Stage(e))):"";
        public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
    }
    private static string DescribeMagEffect(int n)=>n switch {0=>Loc.T("Mag.None"),4=>"Shifta + Deband",6=>"Resta",7=>"Reverser",8=>Loc.T("Mag.Invincibility"),_=>Loc.T("Mag.UninterpretedCode")+n};
    private void ShowEntry()
    {
        detail.Children.Clear(); if(list.SelectedItem is not Entry e)return; var p=e.Parameters; int V(string k)=>p.GetProperty(k).GetInt32();
        var hero=new DockPanel{Margin=new Thickness(0,0,0,8)}; var icon=MagVisuals.Icon("Mags",e.Id,e.Name,64); DockPanel.SetDock(icon,Dock.Left);hero.Children.Add(icon);var title=Text(e.Name,28);title.Margin=new Thickness(12,8,0,0);hero.Children.Add(title);detail.Children.Add(hero);
        detail.Children.Add(new Border{Background=B("#18354A"),CornerRadius=new CornerRadius(6),Padding=new Thickness(10,4,10,4),Child=Text(StageName(Stage(e))+"  •  "+TableName(Feed(e)),14)});
        
        var pages=new TabControl{Margin=new Thickness(0,10,0,0),Background=B("#0B1220"),BorderBrush=B("#304359"),Foreground=Brushes.White}; detail.Children.Add(pages);
        StackPanel Page(string name){var panel=new StackPanel{Margin=new Thickness(8),Background=B("#0B1220")}; pages.Items.Add(new TabItem{Header=name,Content=panel});return panel;}
        var overview=Page(Loc.T("Mag.Overview")); var feeding=Page(Loc.T("Mag.Feeding2")); var evolution=Page(Loc.T("Mag.Evolution"));
        string[] pb = GameConstants.PhotonBlastNames; int b=V("PhotonBlast"); overview.Children.Add(Text("Photon Blast",14)); var pbBadge=MagVisuals.Badge("PhotonBlasts",b.ToString(),b>=0&&b<pb.Length?pb[b]:Loc.T("Mag.None"));
        if(b>=0 && b<pb.Length)
        {
            var description = Loc.PhotonBlastDescription(b);
            var tooltipContent=new StackPanel{MaxWidth=300};
            tooltipContent.Children.Add(new TextBlock{Text=pb[b],Foreground=B("#54D5EC"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,5)});
            tooltipContent.Children.Add(new TextBlock{Text=description,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap});
            var tooltip=new ToolTip{Content=tooltipContent,Background=B("#152233"),Foreground=Brushes.White,BorderBrush=B("#365269"),BorderThickness=new Thickness(1),Padding=new Thickness(10)};
            // Remove the icon's name-only tooltip so the entire badge uses one description.
            if(pbBadge is StackPanel badgeRow)
            {
                foreach(UIElement child in badgeRow.Children)
                    if(child is FrameworkElement element) element.ClearValue(FrameworkElement.ToolTipProperty);
                badgeRow.Background=Brushes.Transparent;
            }
            pbBadge.ToolTip=tooltip;
            ToolTipService.SetInitialShowDelay(pbBadge,150);
            ToolTipService.SetBetweenShowDelay(pbBadge,100);
            ToolTipService.SetShowDuration(pbBadge,12000);
        }
        overview.Children.Add(pbBadge);
        overview.Children.Add(Text(Loc.T("Mag.SpecialEffects"),18));
        var effects=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,0,0,8)}; overview.Children.Add(effects);
        foreach(var x in new[]{("OnBoss",Loc.T("Mag.BossArena")),("OnPBFull",Loc.T("Mag.FullPBGauge")),("OnLowHP",Loc.T("Mag.LowHP")),("OnDeath",Loc.T("Mag.Death"))}) { int n=V(x.Item1); var card=new StackPanel();var label=Text(x.Item2,12);label.Foreground=B("#9BAFC5");card.Children.Add(label);var value=Text(DescribeMagEffect(n),15);value.FontWeight=FontWeights.SemiBold;card.Children.Add(value);effects.Children.Add(new Border{Background=B("#152233"),CornerRadius=new CornerRadius(6),Padding=new Thickness(8,2,8,2),Margin=new Thickness(0,0,6,6),Child=card}); }
        evolution.Children.Add(Text(Loc.T("Mag.ObtainingConditions"),20));
        int form=Convert.ToInt32(e.Id.Substring(2),16); int stage=Stage(e);
        if(stage==4){evolution.Children.Add(Text(Loc.T("Mag.Level100OrAboveMultipleOf5")));foreach(var g in MagPlanner.Candidates(form).GroupBy(x=>MagEvolutionRules.Equation(x.Section))){evolution.Children.Add(Text(g.Key,16));foreach(var c in g.GroupBy(x=>x.ClassIndex)){evolution.Children.Add(Text(MagEvolutionRules.Classes[c.Key]+":",13));var ids=new WrapPanel();foreach(var id in c.Select(x=>x.Section).Distinct()){var badge=SectionIdIcon.Badge(MagEvolutionRules.Sections[id]);badge.Margin=new Thickness(0,2,12,4);ids.Children.Add(badge);}evolution.Children.Add(ids);}}var plan=new Button{Content=Loc.T("Mag.PlanThisMag")};plan.Click+=(_,_)=>{planner?.SelectMag(form);if(navigation!=null)navigation.SelectedIndex=2;};detail.Children.Add(plan);}
        else evolution.Children.Add(Text(stage==0?Loc.T("Mag.InitialMagLevel5"):stage==5?Loc.T("Mag.CellRequirementsOrAvailabilityPendingVerification"):StageName(stage)+" — "+Loc.T("Mag.DetailedRequirementsPendingVerification"),14));
        feeding.Children.Add(Text(Loc.T("Mag.FoodEffects"),20));
        string[] foods = GameConstants.FoodIds; string[] keys = GameConstants.FeedingKeys;
        var grid=MagFeedingTable.Create(false);
        MagFeedingTable.Header(grid,Loc.T("Mag.Food"),false);
        var table=tables[V("FeedTable")]; for(int i=0;i<foods.Length;i++) { MagFeedingTable.Cell(grid,i+1,0,MagFeedingTable.Text(NameOf(catalog.GetProperty(foods[i])),0)); for(int c=0;c<keys.Length;c++){int n=table[i].GetProperty(keys[c]).GetInt32();MagFeedingTable.Cell(grid,i+1,c+1,MagFeedingTable.Text(n.ToString("+0;-0;0"),c+1,n));} } feeding.Children.Add(grid);
        if(stage==4) evolution.Children.Add(Text(Loc.T("Mag.DetailedRequirementsPendingVerification2"),13));
        var sim=new Button{Content=Loc.T("Mag.OpenFeedingSimulator"),Margin=new Thickness(0,6,0,0)}; sim.Click+=(_,_)=>{if(simulator?.PrepareFromEncyclopedia(form,stage switch {0=>InitialMagLevel,1=>FirstEvolutionLevel,2=>SecondEvolutionLevel,3=>ThirdEvolutionLevel,4=>RareEvolutionLevel,_=>0})==true && navigation!=null)navigation.SelectedIndex=1;}; detail.Children.Add(sim);
        pages.SelectedIndex=detailTabIndex;
        pages.SelectionChanged+=(_,args)=>{if(args.Source==pages && pages.SelectedIndex>=0)detailTabIndex=pages.SelectedIndex;};
    }
}
