using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal sealed class OptimizerComparisonWindow : Window
{
    private readonly OptimizerComparison _comparison;
    private readonly IReadOnlyDictionary<string, OptimizerUnit> _catalog;
    private readonly StackPanel _content = new();
    private readonly JsonElement _classes;
    private readonly Slider _viewLevel = new() { Minimum = 1, Maximum = 200, IsSnapToTickEnabled = true, TickFrequency = 1, SmallChange = 1, LargeChange = 10 };
    private readonly TextBlock _levelLabel = Text("", "#63D8F0", true);
    private readonly StackPanel _levelPanel = new();
    private static readonly string[] RareNames = { "Deva", "Rati", "Savitri", "Rukmin", "Pushan", "Diwari", "Sato", "Bhima", "Nidra" };

    internal OptimizerComparisonWindow(OptimizerComparison comparison, IReadOnlyDictionary<string, OptimizerUnit> catalog, JsonElement classes, int? initialLevel = null)
    {
        _comparison = comparison; _catalog = catalog; _classes = classes;
        Title = Loc.T("Compare.Title"); Width = 1200; Height = 750; MinWidth = 680; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Paint("#0B1220"); Foreground = Paint("#EAF4FF"); FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
        var root = new DockPanel { Margin = new Thickness(14) }; Content = root;
        var header = new StackPanel(); header.Children.Add(Text(Title, "#63D8F0", true, 23));
        header.Children.Add(Text(Loc.T("Compare.Hint"), "#9CB5CB", false, 12));
        if (comparison.Entries.Count > 0)
        {
            var request = comparison.Entries[0].Constraints.Request;
            _viewLevel.Minimum = request.Profile.Level;
            _viewLevel.Value = Math.Clamp(initialLevel ?? request.TargetLevel, request.Profile.Level, 200);
        }
        _levelPanel.Children.Add(_levelLabel); _levelPanel.Children.Add(_viewLevel); header.Children.Add(_levelPanel);
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,8,0,0) };
        var clear = new Button { Content = Loc.T("Compare.Clear"), Margin = new Thickness(0,0,8,0) };
        clear.Click += (_, _) => { _comparison.Clear(); Refresh(); };
        var open = new Button { Content = Loc.T("BuildFiles.Open"), Margin = new Thickness(0,0,8,0) };
        open.Click += (_,_) => {
            var entry = OptimizerBuildDialogs.Open(this,_classes,_catalog); if(entry==null) return;
            bool empty = _comparison.Entries.Count==0; var outcome=_comparison.Add(entry);
            if(outcome!=ComparisonAdd.Added) { MessageBox.Show(this,Loc.T("Compare."+outcome)); return; }
            if(empty) { _viewLevel.Minimum=entry.Constraints.Request.Profile.Level; _viewLevel.Value=entry.Constraints.Request.TargetLevel; }
            Refresh();
        };
        actions.Children.Add(open); actions.Children.Add(clear); actions.Children.Add(new Button { Content = Loc.T("Optimizer.Close"), IsCancel = true });
        DockPanel.SetDock(actions, Dock.Bottom); root.Children.Add(actions);
        root.Children.Add(new ScrollViewer { Content = _content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
        _viewLevel.ValueChanged += (_, _) => Refresh();
        Refresh();
    }

    private void Refresh()
    {
        _content.Children.Clear(); var entries = _comparison.Entries.ToArray();
        _levelPanel.Visibility = entries.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (entries.Length == 0) { _content.Children.Add(Text(Loc.T("Compare.Empty"))); return; }
        var request = entries[0].Constraints.Request; var p = request.Profile;
        int level = (int)_viewLevel.Value;
        _levelLabel.Text = Loc.F("Optimizer.ViewAt", level, request.TargetLevel);
        var projections = entries.ToDictionary(e => e, e => OptimizerProgression.ProjectAtLevel(e.Constraints, e.Build, level, _classes, _catalog));
        int Caps(ComparedBuild e) => projections[e].Count(r => r.Cap > 0 && r.Effective >= r.Cap.Value);
        var identity = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,5,0,8) };
        identity.Children.Add(new SectionIdIcon { SectionId = p.SectionId, Width = 22, Height = 22, Margin = new Thickness(0,0,8,0) });
        var title = Text((string.IsNullOrEmpty(p.Name) ? "" : p.Name + " · ") + Loc.F("Optimizer.Identity", p.ClassName, p.SectionId, level), "#63D8F0", true, 16);
        title.Foreground = SectionIdIcon.ColorFor(p.SectionId); identity.Children.Add(title); _content.Children.Add(identity);
        var table = new Grid { MinWidth = 150 + 220 * entries.Length };
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        foreach (var _ in entries) table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 220 });
        void Row(string label, Func<ComparedBuild, int, UIElement> value)
        {
            int r = table.RowDefinitions.Count; table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            void Cell(int col, UIElement item)
            {
                var border = new Border { Background = Paint(r % 2 == 0 ? "#192D40" : "#142234"), Padding = new Thickness(8,4,8,4), Margin = new Thickness(0,0,2,2), Child = item };
                Grid.SetRow(border,r); Grid.SetColumn(border,col); table.Children.Add(border);
            }
            Cell(0, Text(label,"#9CB5CB",true,12));
            for(int i=0;i<entries.Length;i++) Cell(i+1,value(entries[i],i));
        }
        void Values(string label, Func<ComparedBuild,string> f) => Row(label,(e,_)=>Text(f(e)));
        string N(double value) => value.ToString("0.#");
        string UnitName(string? id) => string.IsNullOrEmpty(id) ? Loc.T("Optimizer.FreeSlot") : _catalog.TryGetValue(id, out var u) ? u.Name : id;
        string Form(ComparedBuild e) => e.Build.RequiredMagForm is int f ? RareNames[f-GameConstants.FirstRareForm] : e.Constraints.KeepMag ? Loc.T("Optimizer.KeepMag") : Loc.T("Compare.FreeMag");
        Row(Loc.T("Optimizer.Mode"),(e,i)=> {
            var stack = new StackPanel(); stack.Children.Add(Text($"{i+1} · {Loc.T("Optimizer.Mode." + e.Constraints.Mode)}", "#63D8F0", true, 16));
            var remove = new Button { Content = Loc.T("Compare.Remove"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,3,0,0) };
            remove.Click += (_,_)=> { _comparison.RemoveAt(i); Refresh(); }; var buttons = new WrapPanel(); buttons.Children.Add(remove);
            foreach(bool report in new[]{false,true}) {
                var button=new Button { Content=Loc.T(report?"BuildFiles.Export":"BuildFiles.Save"), Margin=new Thickness(4,3,0,0) };
                button.Click+=(_,_)=>OptimizerBuildDialogs.Save(this,e,report,_classes,_catalog); buttons.Children.Add(button);
            }
            var attach = new Button { Content = Loc.T("TargetBuild.Attach"), Margin = new Thickness(4,3,0,0), IsEnabled = e.Constraints.Request.Profile.CharacterId.HasValue, ToolTip = Loc.T("TargetBuild.AttachHint") };
            attach.Click += (_,_) => OptimizerBuildDialogs.Attach(this,e); buttons.Children.Add(attach);
            stack.Children.Add(buttons); return stack;
        });
        Values(Loc.T("Optimizer.Priorities"),e=>e.Priorities.Count == 0 ? Loc.T("Compare.AllStats") : string.Join(" · ",e.Priorities));
        Row(Loc.T("Compare.Caps"),(e,_)=>Text($"{Caps(e)}/{e.Build.AvailableCaps}", Caps(e) == e.Build.AvailableCaps ? "#F3D54E" : "#63D8F0",true,19));
        Values(Loc.T("Compare.MaterialReserve"),e=>$"{e.Budget.CommonRemaining}/{e.Budget.CommonLimit}");
        Values(Loc.T("Optimizer.AdditionalTitle"),e=>{var a=e.Build.Additional; return Loc.F("Optimizer.MaterialValues",a.Power,a.Defense,a.Mind,a.Evade,a.Luck,a.HP,a.TP);});
        Row(Loc.T("L077"),(e,_)=>{
            var stack=new StackPanel(); stack.Children.Add(Text(Form(e),"#63D8F0",true));
            var mag=e.Build.Mag; int[] vals={mag.Def,mag.Pow,mag.Dex,mag.Mind}; var stats=new TextBlock { TextWrapping=TextWrapping.Wrap };
            for(int i=0;i<4;i++){ if(i>0) stats.Inlines.Add(new System.Windows.Documents.Run(" · ")); stats.Inlines.Add(new System.Windows.Documents.Run($"{GameConstants.StatKeys[i]} {vals[i]}") { Foreground=Paint(GameConstants.StatColors[i]) }); }
            stack.Children.Add(stats); return stack;
        });
        Values(Loc.T("Optimizer.BuildUnits"),e=>string.Join("\n",e.Build.UnitSlots.Select((id,i)=>$"{i+1}. {UnitName(id)}")));
        bool android=MaterialInference.IsAndroid(p.ClassName);
        var vitalReferences = CharacterVitalReferences.ForClass(_classes, p.ClassName);
        foreach(var stat in new[]{"ATP","DFP","MST","ATA","EVP","LCK","HP","TP"})
            Row(stat,(e,_)=>{
                var r=projections[e].Single(x=>x.Stat==stat);
                if(android && (stat=="MST"||stat=="TP")) return Text("—","#9CB5CB");
                int? reference = stat == "HP" ? vitalReferences.HP : stat == "TP" ? vitalReferences.TP : null;
                string val=N(r.Effective)+(r.Cap.HasValue?$" / {r.Cap.Value}":reference.HasValue?$" / {reference.Value}*":"");
                if(r.Excess>0) val+=$" (+{N(r.Excess)})";
                return Text(val,r.Excess>0?"#FF9999":r.Cap.HasValue&&r.Effective>=r.Cap.Value?"#F3D54E":"#EAF4FF",true);
            });
        Values(Loc.T("Optimizer.Wasted"),e=>N(projections[e].Sum(r=>r.Excess)));
        if(request.TargetLevel < 200)
            Values(Loc.T("Optimizer.FutureWasteLabel"),e=>OptimizerProgression.RedundantMaterialsAt200(e.Constraints,e.Build,_classes,_catalog).ToString());
        Row(Loc.T("Optimizer.Milestones"),(e,_)=>{
            string Level(int? n)=>n.HasValue?Loc.F("Optimizer.AtLevel",n.Value):Loc.T("Optimizer.NotAtCap");
            var exp=new Expander { Header=Loc.T("Compare.ShowMilestones"), Foreground=Paint("#9CB5CB"), Content=Text(string.Join("\n",e.Milestones.Select(m=>Loc.F("Optimizer.MilestoneRow",m.Stat,Level(m.WithUnits),Level(m.WithoutUnits)))),"#EAF4FF",false,12) };
            return exp;
        });
        Row(Loc.T("Optimizer.PlanMag"),(e,_)=>{
            var stack=new StackPanel();
            if(!OptimizerMags.CanPlanNew(e.Constraints,e.Build.Mag))
            {
                stack.Children.Add(Text(e.Constraints.KeepMag ? Loc.T("Optimizer.LockedRouteInfo") : "—", "#9CB5CB",false,12));
                return stack;
            }
            var transfers=new CheckBox { Content=Loc.T("Mag.AllowTransfers"), IsChecked=true, Foreground=Paint("#EAF4FF"), Margin=new Thickness(0,0,0,4) };
            if(e.Build.RequiredMagForm.HasValue) stack.Children.Add(transfers);
            var btn=new Button { Content=Loc.T("Optimizer.PlanMag"), IsEnabled=OptimizerMags.CanPlanNew(e.Constraints,e.Build.Mag) };
            btn.Click+=(_,_)=>{ try { var m=e.Build.Mag; var owner=e.Constraints.Request.Profile; var window=new MagEncyclopediaWindow { Owner=this }; window.PrepareOptimizerRoute(owner.ClassName,owner.SectionId,new[]{m.Def,m.Pow,m.Dex,m.Mind},e.Build.RequiredMagForm,transfers.IsChecked==true); window.ShowDialog(); } catch(Exception ex){ MessageBox.Show(this,Loc.T("L100")+ex.Message); } };
            stack.Children.Add(btn); return stack;
        });
        _content.Children.Add(table);
        _content.Children.Add(Text(Loc.T("Optimizer.ViewHint"),"#9CB5CB",false,11));
        _content.Children.Add(Text(Loc.T("Optimizer.MilestoneHint"),"#9CB5CB",false,11));
        _content.Children.Add(Text(Loc.T("Compare.Scope"),"#9CB5CB",false,11));
        _content.Children.Add(Text(Loc.T("Character.MaxHpTpInfo"),"#9CB5CB",false,11));
    }
    private static SolidColorBrush Paint(string hex)=>(SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    private static TextBlock Text(string text,string color="#EAF4FF",bool bold=false,double size=13)=>new(){Text=text,Foreground=Paint(color),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,2)};
}
