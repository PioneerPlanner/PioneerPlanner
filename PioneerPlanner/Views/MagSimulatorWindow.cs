using static PioneerPlanner.Services.GameConstants;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Models;
namespace PioneerPlanner.Views;
public sealed class MagSimulatorWindow : UserControl
{

    static Brush B(string s)=>(Brush)new BrushConverter().ConvertFromString(s)!;
    readonly JsonElement catalog,tables;
    readonly ComboBox form=new(), cls=new(), section=new();
    readonly CheckBox exact=new();
    readonly StackPanel setup=new(), dashboard=new();
    readonly System.Windows.Controls.Primitives.UniformGrid statCards=new(){Columns=2,Rows=2,Margin=new Thickness(0,6,0,4)};
    readonly TextBlock[] statNumbers=new TextBlock[4]; readonly ProgressBar[] statBars=new ProgressBar[4];
    readonly TextBlock headline=new(), details=new(), blasts=new(), changes=new();
    bool editing; int savedClass,savedSection;
    static readonly string[] classes = GameConstants.Classes;
    static readonly string[] colors = GameConstants.StatColors;
    int Category=>Math.Max(0,cls.SelectedIndex)/4;
    bool Female=>cls.SelectedIndex%4==1||cls.SelectedIndex%4==3;
    readonly string[] foodQuantities=Enumerable.Repeat("1",GameConstants.FoodIds.Length).ToArray();
    readonly TextBox[] levels=new TextBox[4]; readonly Slider[] bars=new Slider[4]; readonly TextBlock[] values=new TextBlock[4];
    readonly TextBox iq=new(){Text="0"}, sync=new(){Text=InitialMagSynchro.ToString()};
    readonly ComboBox[] pb=new ComboBox[3];
    readonly TextBlock summary=new(), status=new(); readonly StackPanel foods=new(); readonly StackPanel history=new(){Background=B("#142234")};
    readonly ScrollViewer historyScroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false};
    DockPanel? feedingPanel;
    readonly TextBlock historyHeading=new(), previewBlast=new();
    readonly Expander advanced=new();
    readonly StackPanel previewIcons=new(), activeIcons=new();
    bool loading;
    int requiredLevel;
    readonly TextBlock allocation=new(){TextWrapping=TextWrapping.Wrap};
    Button? startButton, newMagButton;
    readonly Stack<MagSimulator> undo=new();
    readonly List<string> historyEntries=new(); // newest first, one entry per object
    readonly List<int> batchSizes=new(); // newest first
    readonly List<string> batchNames=new();
    Button? undoOneButton, undoBatchButton;
    MagSimulator state=new(); bool active;
    static readonly string[] keys = GameConstants.StatKeys;
    static readonly string[] names = GameConstants.PhotonBlastNames;
    readonly string[] foodIds = GameConstants.FoodIds;
    sealed record Choice(int Id,string Name);
    string GetItemName(JsonElement e)=>e.GetProperty("name").GetProperty(Loc.Language).GetString()??e.GetProperty("name").GetProperty("en").GetString()??"?";
    JsonElement Mag(int n)=>catalog.GetProperty($"02{n:X2}");
    int Param(int n,string k)=>Mag(n).GetProperty("parameters").GetProperty(k).GetInt32();
    TextBlock Text(string s,int size=15)=>new(){Text=s,FontSize=size,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,1,0,1)};
    Button Button(string s,Action a){var b=new Button{Content=s,Margin=new Thickness(2),Padding=new Thickness(6,2,6,2),MinHeight=0,Height=27};b.Click+=(_,_)=>a();return b;}
    void Field(StackPanel p,string s,Control c){var r=new DockPanel{Margin=new Thickness(0,2,0,2)};var l=Text(s,12);l.Width=110;DockPanel.SetDock(l,Dock.Left);r.Children.Add(l);c.Height=26;c.MinHeight=0;c.Padding=new Thickness(4,1,4,1);r.Children.Add(c);p.Children.Add(r);}
    public MagSimulatorWindow(JsonElement catalog,JsonElement tables,int initial)
    {
        this.catalog=catalog;this.tables=tables;Background=B("#0B1220"); Foreground=Brushes.White;
        var root=new Grid{Margin=new Thickness(12),Background=B("#0B1220")};Content=root;
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(390)});root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var left=new StackPanel{Margin=new Thickness(0,0,12,0)};var right=new DockPanel{LastChildFill=true};Grid.SetColumn(right,1);root.Children.Add(new ScrollViewer{Content=left,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});root.Children.Add(right);
        left.Children.Add(setup);left.Children.Add(dashboard);dashboard.Visibility=Visibility.Collapsed;
        setup.Children.Add(Text(Loc.T("Mag.ConfigureMag"),22));
        setup.Children.Add(Text(Loc.T("Mag.ChooseItsFormAndOwner"),12));
        var startNotice=Text(Loc.F("Mag.StartSyncModelNotice", InitialMagSynchro),12);startNotice.Foreground=B("#EBC886");setup.Children.Add(startNotice);
        var transferNotice=Text(Loc.T("Mag.TransferModelNotice"),12);transferNotice.Foreground=B("#EBC886");setup.Children.Add(transferNotice);
        form.DisplayMemberPath="Name";for(int i=0;i<=LastRareForm;i++)form.Items.Add(new Choice(i,GetItemName(Mag(i))));form.SelectedIndex=0;Field(setup,Loc.T("Mag.Form"),form);
        var a=setup;var b=setup;
        foreach(var s in classes)cls.Items.Add(s);cls.SelectedIndex=0;Field(a,Loc.T("L024"),cls);
        foreach(var s in GameConstants.Sections)section.Items.Add(s);section.ItemTemplate=SectionIdIcon.StringTemplate();section.SelectedIndex=0;Field(b,"Section ID",section);
        
        exact.Content=Loc.T("Mag.ExactInitialValuesOtherwiseEstimated");exact.Foreground=Brushes.White;setup.Children.Add(exact);
        var precise=new StackPanel{Visibility=Visibility.Collapsed};setup.Children.Add(precise);exact.Checked+=(_,_)=>precise.Visibility=Visibility.Visible;exact.Unchecked+=(_,_)=>precise.Visibility=Visibility.Collapsed;
        precise.Children.Add(Text(Loc.T("Mag.StatsAndProgress"),16)); precise.Children.Add(allocation);
        for(int i=0;i<4;i++){var row=new Grid{Margin=new Thickness(0,1,0,1)};foreach(int w in new[]{45,45,0,48})row.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(w)});var label=Text(keys[i],14);label.Foreground=B(colors[i]);row.Children.Add(label);levels[i]=new TextBox{Text=i==0?"5":"0",Height=26,MinHeight=0,Padding=new Thickness(4,1,4,1)};Grid.SetColumn(levels[i],1);row.Children.Add(levels[i]);bars[i]=new Slider{Minimum=0,Maximum=99,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new Thickness(5,0,5,0)};Grid.SetColumn(bars[i],2);row.Children.Add(bars[i]);values[i]=Text("0/100",12);Grid.SetColumn(values[i],3);row.Children.Add(values[i]);int j=i;bars[i].ValueChanged+=(_,_)=>values[j].Text=$"{bars[j].Value:0}/100";precise.Children.Add(new Border{Background=B("#152233"),CornerRadius=new CornerRadius(6),Padding=new Thickness(6,3,6,3),Margin=new Thickness(0,2,0,2),Child=row});}
        foreach(var field in levels){NumericInput.Attach(field);field.TextChanged+=(_,_)=>UpdateAllocation();}
        NumericInput.Attach(iq);NumericInput.Attach(sync);
        Field(precise,"IQ (0–200)",iq);Field(precise,Loc.T("Mag.Synchro0120"),sync);
        previewBlast.TextWrapping=TextWrapping.Wrap;previewBlast.Foreground=B("#54D5EC");previewBlast.Margin=new Thickness(0,8,0,4);setup.Children.Add(previewBlast);setup.Children.Add(previewIcons);
        var pbPanel=new StackPanel();advanced.Header=Loc.T("Mag.ExistingPhotonBlastsOptional");advanced.Foreground=Brushes.White;advanced.Content=pbPanel;setup.Children.Add(advanced);
        for(int i=0;i<3;i++){pb[i]=new ComboBox();pb[i].Items.Add(Loc.T("Mag.None"));foreach(var n in names)pb[i].Items.Add(n);pb[i].SelectedIndex=0;Field(pbPanel,$"PB {i+1}",pb[i]);}
        var actions=new WrapPanel();actions.Children.Add(newMagButton=Button(Loc.T("Mag.NewMag"),()=>{requiredLevel=0;form.IsEnabled=true;exact.IsEnabled=true;UpdateAllocation();form.SelectedIndex=0;for(int i=0;i<4;i++){levels[i].Text=i==0?"5":"0";bars[i].Value=0;}iq.Text="0";sync.Text=InitialMagSynchro.ToString();foreach(var p in pb)p.SelectedIndex=0;exact.IsChecked=true;editing=false;Start();}));precise.Children.Add(startButton=Button(Loc.T("Mag.StartSimulation"),Start));
        ActionIcon.Apply(startButton, "IconRun", "PioneerPrimary");
        actions.Children.Add(Button(Loc.T("Mag.Back2"),()=>{if(active){requiredLevel=0;form.IsEnabled=true;exact.IsEnabled=true;UpdateAllocation();cls.SelectedIndex=savedClass;section.SelectedIndex=savedSection;ShowDashboard();}}));actions.Children.Add(Button(Loc.T("Mag.LoadMag"),LoadMag));setup.Children.Add(actions);summary.Foreground=Brushes.White;summary.FontSize=14;summary.TextWrapping=TextWrapping.Wrap;dashboard.Children.Add(activeIcons);dashboard.Children.Add(headline);headline.FontSize=24;headline.Foreground=B("#54D5EC");dashboard.Children.Add(details);details.Foreground=Brushes.White;
        for(int i=0;i<4;i++)
        {
            var card=new StackPanel();
            var label=Text(keys[i],15);label.Foreground=B(colors[i]);label.FontWeight=FontWeights.SemiBold;card.Children.Add(label);
            statNumbers[i]=Text("",20);statNumbers[i].TextAlignment=TextAlignment.Left;card.Children.Add(statNumbers[i]);
            statBars[i]=new ProgressBar{Minimum=0,Maximum=100,Height=10,Foreground=B(colors[i]),Background=B("#29394B"),Margin=new Thickness(0,2,0,0)};
            card.Children.Add(statBars[i]);
            statCards.Children.Add(new Border{Background=B("#152233"),CornerRadius=new CornerRadius(7),Padding=new Thickness(8,4,8,6),Margin=new Thickness(i%2==0?0:3,2,i%2==0?3:0,2),Child=card});
        }
        dashboard.Children.Add(statCards);
        var gaugeNotice=Text(Loc.T("Mag.TransferModelNotice"),12);gaugeNotice.Foreground=B("#EBC886");dashboard.Children.Add(gaugeNotice);
        blasts.Foreground=Brushes.White;blasts.TextWrapping=TextWrapping.Wrap;changes.Foreground=B("#65E0B1");changes.TextWrapping=TextWrapping.Wrap;dashboard.Children.Add(changes);dashboard.Children.Add(summary);
        var controls=new StackPanel{Margin=new Thickness(0,4,0,4)};
        Button ActionButton(string text,Action action)
        {
            var button=Button(text,action);
            button.ClearValue(FrameworkElement.HeightProperty);
            button.MinHeight=30;
            button.Margin=new Thickness(2,2,2,2);
            button.Padding=new Thickness(6,4,6,4);
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            button.FontSize=12;
            return button;
        }
        void ActionRow(Button first,Button second)
        {
            var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Rows=1};
            row.Children.Add(first);row.Children.Add(second);controls.Children.Add(row);
        }
        ActionRow(ActionButton(Loc.T("L018"),Edit),ActionButton(Loc.T("Cell.Use"),UseCell));
        ActionRow(undoOneButton=ActionButton(Loc.T("Mag.Undo1Item"),Undo),undoBatchButton=ActionButton(Loc.T("Mag.UndoBatch"),UndoBatch));
        ActionRow(ActionButton(Loc.T("Mag.Save"),SaveMag),ActionButton(Loc.T("Mag.Load"),LoadMag));
        controls.Children.Add(ActionButton(Loc.T("Mag.BankAction"), Bank));
        dashboard.Children.Add(controls);
        status.Foreground=B("#E5B86A");status.FontSize=11;status.TextWrapping=TextWrapping.Wrap;dashboard.Children.Add(status);
        var heading=Text(Loc.T("Mag.Feeding"),19);heading.FontWeight=FontWeights.SemiBold;heading.Margin=new Thickness(0,0,0,4);DockPanel.SetDock(heading,Dock.Top);right.Children.Add(heading);DockPanel.SetDock(foods,Dock.Top);right.Children.Add(foods);historyHeading.Text=Loc.T("Mag.History");historyHeading.Foreground=Brushes.White;historyHeading.FontSize=16;historyHeading.FontWeight=FontWeights.SemiBold;historyHeading.Margin=new Thickness(0,2,0,4);DockPanel.SetDock(historyHeading,Dock.Top);right.Children.Add(historyHeading);historyScroll.Content=history;right.Children.Add(historyScroll);exact.IsChecked=false;UpdateAllocation();feedingPanel=right;form.SelectionChanged+=(_,_)=>{if(!loading){SetDefaultBlast();ShowPreview();}};SetDefaultBlast();ShowPreview();
    }
    internal bool HasSimulation => active;
    public bool PrepareFromEncyclopedia(int id,int level)
    {
        if(active && MessageBox.Show(Window.GetWindow(this),Loc.T("Mag.ConfigureAnotherMagTheCurrentSimulationWill"),"Pioneer Planner",MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
        savedClass=cls.SelectedIndex;savedSection=section.SelectedIndex;editing=false;loading=true;
        requiredLevel=level;form.SelectedIndex=id;form.IsEnabled=false;exact.IsChecked=true;exact.IsEnabled=false;
        for(int i=0;i<4;i++){levels[i].Text=i==0?"5":"0";bars[i].Value=0;}
        iq.Text="0";sync.Text=InitialMagSynchro.ToString();SetDefaultBlast();advanced.IsExpanded=false;
        setup.Visibility=Visibility.Visible;dashboard.Visibility=Visibility.Collapsed;loading=false;UpdateAllocation();ShowPreview();return true;
    }
    void UpdateAllocation()
    {
        allocation.Visibility=requiredLevel>0||!form.IsEnabled?Visibility.Visible:Visibility.Collapsed;
        int total=0;bool valid=true;
        foreach(var field in levels){if(field==null||!int.TryParse(field.Text,out int n)||n<0||n>MaxMagLevel){valid=false;continue;}total+=n;}
        bool ok=valid&&(requiredLevel>0?total==requiredLevel:total>=InitialMagLevel&&total<=MaxMagLevel);
        allocation.Text=requiredLevel>0?$"{Loc.T("Mag.AllocatedPoints")} : {total} / {requiredLevel}":Loc.T("Mag.EnterStartingLevel5200");
        allocation.Foreground=ok?B("#65E0B1"):B("#E5B86A");if(startButton!=null){startButton.IsEnabled=ok;startButton.Content=editing?Loc.T("Mag.ApplyChanges"):Loc.T("Mag.StartSimulation");}if(newMagButton!=null)newMagButton.Visibility=form.IsEnabled?Visibility.Visible:Visibility.Collapsed;
    }

    void SetDefaultBlast(){if(form.SelectedItem is not Choice c)return;int n=Param(c.Id,"PhotonBlast");for(int i=0;i<3;i++)pb[i].SelectedIndex=i==0&&n>=0&&n<6?n+1:0;}
    void ShowPreview()
    {
        historyScroll.Visibility=Visibility.Collapsed;
        historyHeading.Visibility=Visibility.Collapsed;
        previewIcons.Children.Clear();
        previewBlast.Text="";
        if(form.SelectedItem is not Choice c)return;
        int n=Param(c.Id,"PhotonBlast");
        bool learned=n>=0 && n<names.Length;
        previewBlast.Text=learned ? Loc.T("Mag.LearnedBlast")
            : Loc.T("Mag.FormPhotonBlast")+Loc.T("Mag.None");
        previewIcons.Children.Add(MagVisuals.Badge("Mags",$"02{c.Id:X2}",GetItemName(Mag(c.Id)),36));
        if(learned)previewIcons.Children.Add(MagVisuals.Badge("PhotonBlasts",n.ToString(),names[n],28));
        RenderFoods(c.Id,false);
    }
    void Start(){if(!form.IsEnabled){UpdateAllocation();if(startButton?.IsEnabled!=true)return;}var s=new MagSimulator{Form=((Choice)form.SelectedItem).Id};if(exact.IsChecked!=true){s.Stats=editing?(int[])state.Stats.Clone():GameConstants.InitialMagStats();s.IQ=editing?state.IQ:0;s.Synchro=editing?state.Synchro:InitialMagSynchro;}else {for(int i=0;i<4;i++){if(!int.TryParse(levels[i].Text,out int n)||n<0||n>MaxMagLevel){Error();return;}s.Stats[i]=n*StatScale+(int)bars[i].Value;}if(s.Level<InitialMagLevel||s.Level>MaxMagLevel||!int.TryParse(iq.Text,out s.IQ)||s.IQ<0||s.IQ>MaxMagIQ||!int.TryParse(sync.Text,out s.Synchro)||s.Synchro<0||s.Synchro>MaxMagSynchro){Error();return;}}s.PB=pb.Select(x=>x.SelectedIndex-1).Where(x=>x>=0).ToArray();if(s.PB.Distinct().Count()!=s.PB.Length){Error();return;}bool same=editing&&s.Form==state.Form&&s.IQ==state.IQ&&s.Synchro==state.Synchro&&s.Stats.SequenceEqual(state.Stats)&&s.PB.SequenceEqual(state.PB);state=s;active=true;if(!same){undo.Clear();historyEntries.Clear();batchSizes.Clear();batchNames.Clear();history.Children.Clear();changes.Text="";}status.Text=exact.IsChecked==true?Loc.T("Mag.InitialValuesDeclaredExact"):Loc.T("Mag.EstimatedSimulationInitialGaugesAreApproximate");ShowDashboard();Refresh();}
    void ShowDashboard(){requiredLevel=0;form.IsEnabled=true;exact.IsEnabled=true;UpdateAllocation();editing=false;setup.Visibility=Visibility.Collapsed;dashboard.Visibility=Visibility.Visible;historyScroll.Visibility=Visibility.Visible;historyHeading.Visibility=Visibility.Visible;Refresh();}
    void Edit(){loading=true;editing=true;exact.IsChecked=true;savedClass=cls.SelectedIndex;savedSection=section.SelectedIndex;form.SelectedIndex=state.Form;for(int i=0;i<4;i++){levels[i].Text=(state.Stats[i] / StatScale).ToString();bars[i].Value=state.Stats[i]%StatScale;}iq.Text=state.IQ.ToString();sync.Text=state.Synchro.ToString();for(int i=0;i<3;i++)pb[i].SelectedIndex=i<state.PB.Length?state.PB[i]+1:0;setup.Visibility=Visibility.Visible;dashboard.Visibility=Visibility.Collapsed;loading=false;advanced.IsExpanded=false;UpdateAllocation();ShowPreview();}
    void Error()=>MessageBox.Show(Loc.T("Mag.InvalidValuesTotalLevel5200IQ"));
    void Bank()
    {
        if (!active) return;
        var before = state.Copy();
        state.Bank();
        if (state.Stats.SequenceEqual(before.Stats))
        {
            changes.Text = Loc.T("Mag.BankNoChange");
            return;
        }
        string name = Loc.T("Mag.BankAction");
        undo.Push(before);
        batchNames.Insert(0,name);
        batchSizes.Insert(0,1);
        string delta = string.Join("  ", keys.Select((key,i) => $"{key} {before.Stats[i]%StatScale} → {state.Stats[i]%StatScale}"));
        historyEntries.Insert(0,$"{undo.Count}. {name} — Lv {state.Level} | {delta}");
        Refresh();
    }
    int BankCount() => batchNames.Count(name => name == Loc.T("Mag.BankAction",true) || name == Loc.T("Mag.BankAction",false));
    void Undo()=>UndoItems(1);
    void UndoBatch(){if(batchSizes.Count>0)UndoItems(batchSizes[0]);}
    void UndoItems(int count){
        if(undo.Count==0||batchSizes.Count==0)return;
        count=Math.Min(count,batchSizes[0]);
        for(int i=0;i<count;i++){state=undo.Pop();historyEntries.RemoveAt(0);}
        batchSizes[0]-=count;
        if(batchSizes[0]==0){batchSizes.RemoveAt(0);batchNames.RemoveAt(0);}
        changes.Text="";Refresh();
    }
    void RenderHistory(){
        history.Children.Clear();int offset=0;var snapshots=undo.ToArray();
        for(int b=0;b<batchSizes.Count;b++){
            int count=batchSizes[b];int end=offset+count;
            var before=snapshots[end-1];var after=offset==0?state:snapshots[offset-1];
            var exp=new Expander{Header=$"{count} × {batchNames[b]}  •  Lv {before.Level} → {after.Level}",Foreground=Brushes.White,Background=B("#142234"),Margin=new Thickness(2),IsExpanded=false};
            var detailsPanel=new StackPanel();
            for(int j=end-1;j>=offset;j--)detailsPanel.Children.Add(new TextBlock{Text=historyEntries[j],Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12,2,4,2)});
            exp.Content=detailsPanel;history.Children.Add(exp);offset=end;
        }
        if(undoOneButton!=null)undoOneButton.IsEnabled=undo.Count>0;
        if(undoBatchButton!=null){undoBatchButton.IsEnabled=batchSizes.Count>0;undoBatchButton.Content=Loc.T("Mag.UndoBatch")+(batchSizes.Count>0?$" ({batchSizes[0]})":"");}
    }
    void FeedBatch(int food,int count){
        if(!active)return;
        batchSizes.Insert(0,0);batchNames.Insert(0,GetItemName(catalog.GetProperty(foodIds[food])));
        for(int i=0;i<count;i++){Feed(food,false);batchSizes[0]++;}
        Refresh();
    }
    void Feed(int i,bool refresh=true){if(!active)return;var previous=state.Copy();undo.Push(previous);state.Feed(tables[Param(state.Form,"FeedTable")][i],Category,section.SelectedIndex,Female,n=>Param(n,"PhotonBlast"));string entry=$"{undo.Count}. {GetItemName(catalog.GetProperty(foodIds[i]))} — Lv {state.Level}";if(previous.Level!=state.Level)entry+=$"  |  {Loc.T("Mag.LEVEL")}{state.Level-previous.Level} ({previous.Level} → {state.Level})";if(previous.Form!=state.Form)entry+=$"  |  {Loc.T("Mag.Evolution")}: {GetItemName(Mag(previous.Form))} → {GetItemName(Mag(state.Form))}";foreach(int p in state.PB.Except(previous.PB))entry+=$"  |  PB: {names[p]}";historyEntries.Insert(0,entry);if(refresh)Refresh();}
    void UseCell()
    {
        if (!active) return;
        var dialog = new Window { Title=Loc.T("Cell.Use"), Width=610, Height=440, MinWidth=460, MinHeight=330,
            Owner=Window.GetWindow(this), WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=B("#0B1220"), Foreground=Brushes.White, FontSize=14 };
        var dock=new DockPanel{Margin=new Thickness(18)}; dialog.Content=dock;
        var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=Button(Loc.T("L028"),()=>dialog.DialogResult=false);cancel.IsCancel=true;footer.Children.Add(cancel);
        var apply=Button(Loc.T("Cell.Apply"),()=>{});apply.IsDefault=true;footer.Children.Add(apply);DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
        var body=new StackPanel();dock.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        body.Children.Add(Text(Loc.T("Cell.Use"),22));
        body.Children.Add(Text($"{GetItemName(Mag(state.Form))} · Lv {state.Level} · IQ {state.IQ} · Sync {state.Synchro}%",14));
        body.Children.Add(Text(Loc.T("Cell.Scope"),12));
        var choices=new ComboBox{Margin=new Thickness(0,8,0,8),MinHeight=32,MaxDropDownHeight=280};
        foreach(var rule in MagCells.Rules)
            choices.Items.Add(GetItemName(catalog.GetProperty(rule.ItemId))+" → "+GetItemName(Mag(MagCells.Target(rule,section.SelectedIndex))));
        body.Children.Add(choices);
        var levelInput=new TextBox{Text="",MinHeight=30};NumericInput.Attach(levelInput);
        var levelRow=new StackPanel();levelRow.Children.Add(Text(Loc.T("Cell.OwnerLevel"),12));levelRow.Children.Add(levelInput);body.Children.Add(levelRow);
        var requirements=new TextBlock{Foreground=B("#A0B6CC"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)};body.Children.Add(requirements);
        var availability=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};body.Children.Add(availability);
        int OwnerLevel(MagCells.Rule r) => r.MinOwnerLevel==0 ? 1 : int.TryParse(levelInput.Text,out int n)?n:0;
        void Update()
        {
            if(choices.SelectedIndex<0){apply.IsEnabled=false;return;}
            var rule=MagCells.Rules[choices.SelectedIndex];
            levelRow.Visibility=rule.MinOwnerLevel>0?Visibility.Visible:Visibility.Collapsed;
            var lines=new List<string>();
            if(rule.NormalOnly)lines.Add(Loc.T("Cell.Normal"));
            if(rule.ThirdFormOnly)lines.Add(Loc.T("Cell.Third"));
            if(rule.RequiredForm>=0)lines.Add(Loc.F("Cell.RequiredForm",GetItemName(Mag(rule.RequiredForm))));
            if(rule.MinMagLevel>0)lines.Add(Loc.F("Cell.MagLevel",rule.MinMagLevel));
            if(rule.MinOwnerLevel>0)lines.Add(Loc.F("Cell.MinOwnerLevel",rule.MinOwnerLevel));
            if(rule.MinIQ>0)lines.Add($"IQ ≥ {rule.MinIQ}");
            if(rule.MinSync>0)lines.Add($"Synchro ≥ {rule.MinSync}%");
            if(rule.StatCount>0)lines.Add(Loc.F("Cell.StatThreshold",rule.StatCount,rule.StatThreshold));
            requirements.Text=string.Join("\n",lines);
            bool valid=MagCells.CanApply(state,rule,section.SelectedIndex,OwnerLevel(rule));
            apply.IsEnabled=valid;availability.Text=Loc.T(valid?"Cell.Ready":"Cell.NotReady");availability.Foreground=B(valid?"#65E0B1":"#E5B86A");
        }
        choices.SelectionChanged+=(_,_)=>Update();levelInput.TextChanged+=(_,_)=>Update();choices.SelectedIndex=0;
        apply.Click+=(_,_)=>{
            if(choices.SelectedIndex<0)return;
            var rule=MagCells.Rules[choices.SelectedIndex];var previous=state.Copy();
            if(!MagCells.TryApply(state,rule,section.SelectedIndex,OwnerLevel(rule))){Update();return;}
            string name=GetItemName(catalog.GetProperty(rule.ItemId));
            undo.Push(previous);batchSizes.Insert(0,1);batchNames.Insert(0,name);
            historyEntries.Insert(0,$"{undo.Count}. {name} — Lv {state.Level} | {Loc.T("Mag.Evolution")}: {GetItemName(Mag(previous.Form))} → {GetItemName(Mag(state.Form))}");
            Refresh();dialog.DialogResult=true;
        };
        dialog.ShowDialog();
    }
    int CellActionCount()
    {
        var names=new HashSet<string>(StringComparer.Ordinal);
        foreach(var rule in MagCells.Rules)
        {
            var item=catalog.GetProperty(rule.ItemId).GetProperty("name");
            foreach(var language in new[]{"fr","en"})if(item.TryGetProperty(language,out var name)&&name.GetString() is string n)names.Add(n);
        }
        return batchNames.Select((name,i)=>names.Contains(name)?batchSizes[i]:0).Sum();
    }
    void SaveMag(){if(!active)return;var dialog=new SaveFileDialog{Filter="Pioneer Planner Mag (*.json)|*.json",DefaultExt=".json",FileName=GetItemName(Mag(state.Form))+"-Lv"+state.Level+".json"};if(dialog.ShowDialog()!=true)return;try{var save=new SavedMag{State=state.Copy(),Undo=undo.ToArray(),History=historyEntries.ToArray(),BatchSizes=batchSizes.ToArray(),BatchNames=batchNames.ToArray(),ClassIndex=cls.SelectedIndex,SectionIndex=section.SelectedIndex,Exact=exact.IsChecked==true};MagSaveService.Write(dialog.FileName,save);}catch(Exception ex){MessageBox.Show(ex.Message);}}
    void LoadMag(){var dialog=new OpenFileDialog{Filter="Pioneer Planner Mag (*.json)|*.json"};if(dialog.ShowDialog()!=true)return;try{var save=MagSaveService.Read(dialog.FileName,catalog,Loc.T("Mag.InvalidSave"));if(active&&MessageBox.Show(Loc.T("Mag.ReplaceCurrentSimulation"),"Pioneer Planner",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;state=save.State;undo.Clear();foreach(var old in save.Undo.Reverse())undo.Push(old);historyEntries.Clear();historyEntries.AddRange(save.History);batchSizes.Clear();batchNames.Clear();
        var batches=MagSaveService.GetBatches(save);
        batchSizes.AddRange(batches.Sizes);batchNames.AddRange(batches.Names);
        cls.SelectedIndex=save.ClassIndex;section.SelectedIndex=save.SectionIndex;exact.IsChecked=save.Exact;active=true;changes.Text="";status.Text=save.Exact?Loc.T("Mag.InitialValuesDeclaredExact"):Loc.T("Mag.EstimatedSimulation");ShowDashboard();}catch(Exception ex){MessageBox.Show(ex.Message);}}
    void Refresh(){headline.Text=$"{GetItemName(Mag(state.Form))} • Lv {state.Level}/200";details.Inlines.Clear();details.Inlines.Add(new System.Windows.Documents.Run($"{cls.SelectedItem} • "));details.Inlines.Add(new System.Windows.Documents.InlineUIContainer(SectionIdIcon.Badge(section.SelectedItem as string ?? "")){BaselineAlignment=BaselineAlignment.Center});details.Inlines.Add(new System.Windows.Documents.Run($"   |   IQ {state.IQ}/200   |   Sync {state.Synchro}/120%"));for(int i=0;i<4;i++){statNumbers[i].Text=$"{state.Stats[i] / StatScale}   ·   {state.Stats[i]%StatScale}/100";statBars[i].Value=state.Stats[i]%StatScale;}activeIcons.Children.Clear();activeIcons.Children.Add(MagVisuals.Icon("Mags",$"02{state.Form:X2}",GetItemName(Mag(state.Form)),48));var pbRow=new WrapPanel();foreach(int i in state.PB)pbRow.Children.Add(MagVisuals.Badge("PhotonBlasts",i.ToString(),names[i],26));activeIcons.Children.Add(pbRow);int cellCount=CellActionCount(), feedCount=undo.Count-cellCount-BankCount();summary.Text=Loc.T("Mag.Foods")+feedCount+" • "+Loc.T("Mag.MinimumCycles")+((feedCount+2)/3)+(cellCount>0?" • "+Loc.F("Cell.Used",cellCount):"");if(undo.Count>0){var prev=undo.Peek();changes.Text=string.Join("  ",keys.Select((k,i)=>$"{k} {(state.Stats[i]-prev.Stats[i]):+0;-0;0}"));if(prev.Form!=state.Form)changes.Text+=" • "+Loc.T("Mag.Evolution2");}RenderHistory();RenderFoods(state.Form,true);}
    void RenderFoods(int mag,bool enabled){foods.Children.Clear();var table=tables[Param(mag,"FeedTable")];
        var grid=MagFeedingTable.Create(true);
        void Put(UIElement e,int r,int c)=>MagFeedingTable.Cell(grid,r,c,e);
        MagFeedingTable.Header(grid,Loc.T("Mag.Food"),true,Loc.T("Mag.Qty"));
        for(int i=0;i<GameConstants.FoodIds.Length;i++){int j=i;var food=table[i];var qty=new TextBox{Text=foodQuantities[j],Height=25,MinHeight=0,Padding=new Thickness(3,1,3,1),Margin=new Thickness(2)};NumericInput.Attach(qty);qty.TextChanged+=(_,_)=>foodQuantities[j]=qty.Text;var button=Button(GetItemName(catalog.GetProperty(foodIds[i])),()=>{if(!int.TryParse(qty.Text,out int n)||n<1||n>1000){MessageBox.Show(Loc.T("Mag.Quantity1To1000"));return;}FeedBatch(j,n);});button.FontSize=11;if(enabled){Put(button,i+1,0);Put(qty,i+1,1);}else{Put(MagFeedingTable.Text(GetItemName(catalog.GetProperty(foodIds[i])),0),i+1,0);Put(MagFeedingTable.Text("—",1),i+1,1);}int col=2;foreach(var k in keys.Concat(new[]{"IQ","Synchro"})){int v=food.GetProperty(k).GetInt32();Put(MagFeedingTable.Text(v.ToString("+0;-0;0"),col,v),i+1,col);col++;}}foods.Children.Add(grid);}
}
