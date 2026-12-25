using static PioneerPlanner.Services.GameConstants;
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Documents;
using Microsoft.Win32;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
namespace PioneerPlanner.Views;
public sealed class MagPlannerView : UserControl
{

    static Brush B(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    sealed record Choice(int Id,string Name){public override string ToString()=>Name;}
    readonly ComboBox target=new(),cls=new(),sid=new(),profile=new();readonly TextBox[] stats=new TextBox[4];
    readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White};
    readonly ListBox output=new(){Background=B("#0B1220"),Foreground=Brushes.White,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
    readonly CheckBox _allowTransfers=new(){IsChecked=true,Foreground=Brushes.White};
    readonly CheckBox anyMag=new(){Foreground=Brushes.White}; readonly CheckBox full=new(){Foreground=Brushes.White}; readonly Button run=new(),cancel=new(); readonly CheckBox advanced=new(){Foreground=Brushes.White}; readonly StackPanel options=new(); readonly StackPanel conditions=new(); CancellationTokenSource? cts;
    bool _preferPrimary;
    MagRouteReport? currentReport;
    private bool resultPage;
    internal MagRouteReport? VisibleReport => resultPage ? currentReport : null;
    string exportText="";
    static readonly string[] pbNames = GameConstants.PhotonBlastNames;
    static void StyleCheck(CheckBox cb) => cb.Margin = new Thickness(0,3,8,3);
    static ToolTip PhotonTip(int index)
    {
        string description = Loc.PhotonBlastDescription(index);
        var content=new StackPanel{MaxWidth=280};
        content.Children.Add(new TextBlock{Text=pbNames[index],Foreground=B("#54D5EC"),FontWeight=FontWeights.SemiBold,FontSize=14,Margin=new Thickness(0,0,0,5)});
        content.Children.Add(new TextBlock{Text=description,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap});
        return new ToolTip{Content=content,Background=B("#152233"),Foreground=Brushes.White,BorderBrush=B("#304B60"),BorderThickness=new Thickness(1),Padding=new Thickness(10),Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
    }
    static readonly string[] classes = GameConstants.Classes;
    static readonly string[] sectionNames = GameConstants.Sections;
    static readonly string[] sectionColors = GameConstants.SectionColors;
    static readonly string[] foods = GameConstants.FoodIds;

    static string NameOf(JsonElement item)=>item.GetProperty("name").GetProperty(Loc.Language).GetString()??"????";
    public void SelectMag(int id){var choice=target.Items.Cast<Choice>().FirstOrDefault(x=>x.Id==id);if(choice!=null&&anyMag.IsEnabled){anyMag.IsChecked=false;target.SelectedItem=choice;}}
    // Called on a fresh planner: exact stats, optional rare form, no imposed PB.
    internal void PrepareOptimizerRoute(string className, string sectionId, int[] goal, int? form = null, bool allowTransfers = true)
    {
        int c=Array.IndexOf(classes,className), s=Array.IndexOf(sectionNames,sectionId);
        if(cts!=null || c<0 || s<0 || goal.Length!=4 || goal.Any(v=>v<0 || v>MaxMagLevel) ||
            goal[0]<InitialMagLevel || goal.Sum()<=InitialMagLevel || goal.Sum()>MaxMagLevel)
            throw new ArgumentException(Loc.T("Mag.InvalidStats"));
        _preferPrimary=form.HasValue;
        cls.SelectedIndex=c; sid.SelectedIndex=s;
        advanced.IsChecked=true;
        // Set the exact goal before switching to unrestricted final form.
        for(int i=0;i<4;i++) stats[i].Text=goal[i].ToString();
        if (form.HasValue)
        {
            var choice = target.Items.Cast<Choice>().FirstOrDefault(x => x.Id == form.Value);
            if (choice == null || goal.Sum() != MaxMagLevel) throw new ArgumentException(Loc.T("Mag.InvalidStats"));
            anyMag.IsChecked=false; target.SelectedItem=choice;
            // Rare recipes may use other classes/IDs to reach the evolution.
            _allowTransfers.IsChecked=allowTransfers;
        }
        else anyMag.IsChecked=true;
    }
    internal void StartOptimizerRoute()
    {
        if(cts==null && run.IsEnabled) run.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    private bool closed;
    internal void Stop() { closed = true; cts?.Cancel(); }

    internal MagPlannerView(JsonElement catalog,JsonElement tables, ToolSession session,string? profileRoot=null){
        var root=new Grid{Background=B("#0B1220"),Margin=new Thickness(12)};root.ColumnDefinitions.Add(new(){Width=new GridLength(300)});root.ColumnDefinitions.Add(new());Content=root;
        var left=new StackPanel{Margin=new Thickness(0,0,16,0)};root.Children.Add(new ScrollViewer{Content=left,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        StackPanel fields=left; void Field(string name,Control control){fields.Children.Add(new TextBlock{Text=name,Foreground=Brushes.White,Margin=new Thickness(0,6,0,3)});fields.Children.Add(control);}
        foreach(var p in catalog.EnumerateObject().Where(p=>p.Value.GetProperty("category").GetString()=="mag").OrderBy(p=>NameOf(p.Value))){int id=Convert.ToInt32(p.Name.Substring(2),16);if((id>=FirstRareForm&&id<=LastRareForm)&&NameOf(p.Value)!="????")target.Items.Add(new Choice(id,NameOf(p.Value)));}
        target.SelectedItem=target.Items.Cast<Choice>().FirstOrDefault(x=>x.Name=="Sato")??target.Items.Cast<Choice>().First();left.Children.Add(new TextBlock{Text=Loc.T("Mag.MagObjective"),FontSize=22,Foreground=B("#54D5EC"),Margin=new Thickness(0,0,0,7)});anyMag.Content=Loc.T("Mag.AllMagsNoRequiredFinalForm");left.Children.Add(anyMag);Field(Loc.T("Mag.TargetMag"),target);var targetLabel=left.Children[left.Children.Count-2];
        left.Children.Insert(1, new TextBlock{Text=Loc.F("Mag.StartSyncModelNotice", InitialMagSynchro),Foreground=B("#EBC886"),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,0,0,5)});
        left.Children.Insert(2, new TextBlock{Text=Loc.T("Mag.TransferModelNotice"),Foreground=B("#EBC886"),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,0,0,7)});
        ContextHelp.Attach(anyMag,"Help.Mag.Any"); ContextHelp.Attach(target,"Help.Mag.Target");
        var freeOwnerPanel=new StackPanel{Visibility=Visibility.Collapsed};
        freeOwnerPanel.Children.Add(new TextBlock{Text=Loc.T("Mag.FeedingCharacter"),Foreground=B("#54D5EC"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,3)});
        var ownerFields=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        var classField=new StackPanel{Margin=new Thickness(0,0,5,0)};var sectionField=new StackPanel{Margin=new Thickness(5,0,0,0)};
        classField.Children.Add(new TextBlock{Text=Loc.T("L024"),Foreground=Brushes.White,Margin=new Thickness(0,3,0,3)});classField.Children.Add(cls);
        sectionField.Children.Add(new TextBlock{Text="Section ID",Foreground=Brushes.White,Margin=new Thickness(0,3,0,3)});sectionField.Children.Add(sid);
        ContextHelp.Attach(cls,"Help.Mag.Owner"); ContextHelp.Attach(sid,"Help.Mag.Owner");
        ownerFields.Children.Add(classField);ownerFields.Children.Add(sectionField);freeOwnerPanel.Children.Add(ownerFields);
        var ownerHint=new TextBlock{Text=Loc.T("Mag.RouteWithoutCharacterTransfers"),Foreground=B("#A3BBD0"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)};
        freeOwnerPanel.Children.Add(ownerHint);
        left.Children.Add(freeOwnerPanel);
        profile.ItemsSource=new[]{Loc.T("Mag.PhysicalPOWDEX"),Loc.T("Mag.TechniquesMINDDEX"),Loc.T("Mag.HybridPOWMIND")};profile.SelectedIndex=0;Field(Loc.T("Mag.BuildProfile"),profile);var profileLabel=left.Children[left.Children.Count-2];
        ContextHelp.Attach(profile,"Help.Mag.Profile");
        left.Children.Add(new Border{Background=B("#152233"),CornerRadius=new CornerRadius(8),Padding=new Thickness(8),Margin=new Thickness(0,6,0,6),Child=conditions});full.Content=Loc.T("Mag.ContinueToLevel200");left.Children.Add(full);
        ContextHelp.Attach(full,"Help.Mag.Full");
        var transfers=_allowTransfers; transfers.Content=Loc.T("Mag.AllowTransfers");
        left.Children.Add(transfers);
        var bank = new CheckBox { Content=Loc.T("Mag.BankOption"), Foreground=Brushes.White, IsChecked=false };
        var shorter = new CheckBox { Content=Loc.T("Mag.FewerItems"), Foreground=Brushes.White, IsChecked=false };
        StyleCheck(bank);
        StyleCheck(shorter);
        left.Children.Add(bank);
        left.Children.Add(shorter);
        ContextHelp.Attach(transfers,"Mag.TemporarilyTransferTheMagToAnotherCharacter");
        var pbPanel=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};var pbChecks=pbNames.Select((name,i)=>new CheckBox{Content=name,Foreground=Brushes.White,Margin=new Thickness(0,3,10,3),IsChecked=false,ToolTip=PhotonTip(i)}).ToArray();
        foreach(var cb in new[]{full,transfers,advanced,anyMag}.Concat(pbChecks))StyleCheck(cb);
        bool autoShown=false, updatingPB=false;
        var obtained=new TextBlock{Foreground=B("#54D5EC"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,4)};
        foreach(var pb in pbChecks){ToolTipService.SetInitialShowDelay(pb,150);ToolTipService.SetShowDuration(pb,12000);}
        var pbLabel=new TextBlock{Text=Loc.T("Mag.DesiredPhotonBlasts0To3"),Foreground=Brushes.White,Margin=new Thickness(0,8,0,3)};
        ContextHelp.Attach(pbLabel,"Help.Mag.PB"); left.Children.Add(pbLabel);left.Children.Add(pbPanel);left.Children.Add(obtained);
        foreach(var cb in pbChecks){pbPanel.Children.Add(cb);cb.Checked+=(_,_)=>{if(!updatingPB){autoShown=false;obtained.Text="";}if(pbChecks.Count(x=>x.IsChecked==true)>3)cb.IsChecked=false;};cb.Unchecked+=(_,_)=>{if(!updatingPB){autoShown=false;obtained.Text="";}};}advanced.Content=new TextBlock{Text=Loc.T("Mag.AdvancedMode"),Foreground=Brushes.White};left.Children.Add(advanced);left.Children.Add(options);fields=options;options.Visibility=Visibility.Collapsed;advanced.Checked+=(_,_)=>{options.Visibility=Visibility.Visible;profile.Visibility=profileLabel.Visibility=full.Visibility=Visibility.Collapsed;};advanced.Unchecked+=(_,_)=>{options.Visibility=Visibility.Collapsed;profile.Visibility=profileLabel.Visibility=full.Visibility=Visibility.Visible;};
        ContextHelp.Attach(advanced,"Help.Mag.Advanced");
        cls.ItemsSource=classes;cls.SelectedIndex=0;sid.ItemsSource=sectionNames;sid.ItemTemplate=SectionIdIcon.StringTemplate();sid.SelectedIndex=0;
        string[] keys = GameConstants.StatKeys;string[] defaults={"5","150","45","0"};
        string[] statColors = GameConstants.StatColors;
        var statGrid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,4,0,8)};
        for(int i=0;i<4;i++){
            stats[i]=new TextBox{Text=defaults[i],MinHeight=30,Padding=new Thickness(8,4,8,4)};NumericInput.Attach(stats[i]);
            ContextHelp.Attach(stats[i],"Help.Mag.Advanced");
            var cell=new StackPanel{Margin=new Thickness(4)};
            cell.Children.Add(new TextBlock{Text=keys[i],Foreground=B(statColors[i]),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,4)});cell.Children.Add(stats[i]);statGrid.Children.Add(cell);
        }
        options.Children.Add(statGrid);
        var balanceHint=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)};
        options.Children.Add(new Border{Background=B("#152233"),CornerRadius=new CornerRadius(8),Padding=new Thickness(9),Margin=new Thickness(0,0,0,7),Child=balanceHint});
        void UpdateConditions(){
            bool isFree=anyMag.IsChecked==true;
            freeOwnerPanel.Visibility=(isFree||(_preferPrimary && advanced.IsChecked==true))?Visibility.Visible:Visibility.Collapsed;
            bank.Visibility=isFree || transfers.IsChecked!=true ? Visibility.Collapsed : Visibility.Visible;
            transfers.Visibility=isFree?Visibility.Collapsed:Visibility.Visible;
            ownerHint.Text=Loc.T(isFree?"Mag.RouteWithoutCharacterTransfers": "Mag.LateTransferPreference");
            if(target.SelectedItem is not Choice x)return;
            if(anyMag.IsChecked==true){
                conditions.Children.Clear();
                conditions.Children.Add(new TextBlock{Text=Loc.T("Mag.FreeEvolution"),Foreground=B("#54D5EC"),FontSize=16,FontWeight=FontWeights.SemiBold});
                conditions.Children.Add(new TextBlock{Text=Loc.T("Mag.NoRequiredFinalFormANonRare"),Foreground=B("#A3BBD0"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,4)});
                if(advanced.IsChecked!=true){var simple=MagRecipeSelection.FreeGoal(full.IsChecked==true,profile.SelectedIndex);conditions.Children.Add(new TextBlock{Text=Loc.T("Mag.Target")+string.Join(" / ",keys.Select((k,i)=>k+" "+simple[i])),Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)});}
                var valuesFree=new int[4]; bool validFree=true;
                for(int k=0;k<4;k++) validFree &= int.TryParse(stats[k].Text,out valuesFree[k])&&valuesFree[k]>=0&&valuesFree[k]<=MaxMagLevel;
                int sum=valuesFree.Sum(); validFree &= valuesFree[0]>=InitialMagLevel&&sum>=InitialMagLevel+1&&sum<=MaxMagLevel;
                balanceHint.Foreground=B(validFree?"#48E2B3":"#FFC43D");
                balanceHint.Text=Loc.T("Mag.Total")+sum+" / 200\n"+(validFree?Loc.T("Mag.ValidSearchInputFeasibilityNotGuaranteed"):Loc.T("Mag.MinimumDEF5TotalBetween6And"));
                return;
            }
            var cc=MagPlanner.Candidates(x.Id);
            var groups=cc.GroupBy(z=>MagEvolutionRules.Equation(z.Section)).ToArray();
            conditions.Children.Clear();
            conditions.Children.Add(new TextBlock{Text=Loc.T("Mag.EvolutionConditions"),Foreground=B("#54D5EC"),FontSize=16,FontWeight=FontWeights.SemiBold});
            conditions.Children.Add(new TextBlock{Text=Loc.T("Mag.Level10050PointsOnEachSide"),Foreground=B("#A3BBD0"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)});
            
            foreach(var group in groups){
                var equation=new TextBlock{FontSize=17,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};
                foreach(var part in group.Key.Split(' ')){int index=Array.IndexOf(keys,part);equation.Inlines.Add(new Run(part+" "){Foreground=index>=0?B(statColors[index]):Brushes.White});}
                conditions.Children.Add(equation);
                foreach(var cg in group.GroupBy(z=>string.Join(",",group.Where(y=>y.ClassIndex==z.ClassIndex).Select(y=>y.Section))).Select(g=>new{Classes=g.Select(z=>z.ClassIndex).Distinct(),Sections=g.Select(z=>z.Section).Distinct()})){
                    conditions.Children.Add(new TextBlock{Text=string.Join(" / ",cg.Classes.Select(i=>classes[i])),Foreground=Brushes.White,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
                    var ids=new WrapPanel{Margin=new Thickness(0,4,0,8)};
                    foreach(int id in cg.Sections)ids.Children.Add(new Border{Background=B("#203348"),CornerRadius=new CornerRadius(4),Padding=new Thickness(7,3,7,3),Margin=new Thickness(0,0,5,4),Child=SectionIdIcon.Badge(sectionNames[id])});
                    conditions.Children.Add(ids);
                }
            }
            var values=new int[4];
            for(int i=0;i<4;i++)if(!int.TryParse(stats[i].Text,out values[i])||values[i]<0||values[i]>MaxMagLevel){balanceHint.Text=Loc.T("Mag.EnterFourValidValues");balanceHint.Foreground=B("#FFC43D");return;}
            int total=values.Sum();
            var possible=groups.Select(g=>{int section=g.First().Section;int l=section%3==0?values[0]+values[2]:section%3==1?values[0]+values[3]:values[0]+values[1];return (Equation:g.Key,Left:l,Right:total-l);}).ToArray();
            bool valid=values[0]>=InitialMagLevel&&total>=RareEvolutionLevel&&total<=MaxMagLevel&&possible.Any(g=>g.Left>=50&&g.Right>=50);
            balanceHint.Foreground=B(valid?"#48E2B3":"#FFC43D");
            balanceHint.Text=(valid?Loc.T("Mag.MathematicallyCompatibleDistribution"):Loc.T("Mag.CheckDistribution"))+"\n"+Loc.T("Mag.Total")+total+" / 200\n"+string.Join("\n",possible.Select(g=>g.Equation+" : "+g.Left+" / "+g.Right+(g.Left<50||g.Right<50?Loc.T("Mag.ShortBy")+(50-Math.Min(g.Left,g.Right)):"")))+"\n"+
                Loc.T("Mag.EachSideMustBeAbleToReach");
        }
        target.SelectionChanged+=(_,_)=>{UpdateConditions();output.Items.Clear();status.Text="";};
        foreach(var field in stats)field.TextChanged+=(_,_)=>UpdateConditions();
        anyMag.Checked+=(_,_)=>{target.Visibility=targetLabel.Visibility=Visibility.Collapsed;freeOwnerPanel.Visibility=Visibility.Visible;UpdateConditions();};
        anyMag.Unchecked+=(_,_)=>{target.Visibility=targetLabel.Visibility=Visibility.Visible;freeOwnerPanel.Visibility=Visibility.Collapsed;UpdateConditions();};
        profile.SelectionChanged+=(_,_)=>UpdateConditions();full.Checked+=(_,_)=>UpdateConditions();full.Unchecked+=(_,_)=>UpdateConditions();advanced.Checked+=(_,_)=>UpdateConditions();advanced.Unchecked+=(_,_)=>UpdateConditions();
        UpdateConditions();
        ContextHelp.Attach(run,"Help.Mag.Search");
        ActionIcon.Apply(run, "IconRun", "PioneerPrimary");
        run.Content=Loc.T("Mag.GenerateRoute");cancel.Content=Loc.T("L028");cancel.IsEnabled=false;left.Children.Add(run);left.Children.Add(new TextBlock{Text=Loc.T("Mag.BoundedSearchNoResultDoesNotMean"),Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
        var clearPB=new Button{Content=Loc.T("Mag.ClearAll")};left.Children.Insert(left.Children.IndexOf(obtained)+1,clearPB);clearPB.Click+=(_,_)=>{updatingPB=true;foreach(var cb in pbChecks)cb.IsChecked=false;updatingPB=false;autoShown=false;obtained.Text="";};
        var right=new DockPanel();
        var resultItemStyle=new Style(typeof(ListBoxItem));
        resultItemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        resultItemStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(0)));
        resultItemStyle.Setters.Add(new Setter(UIElement.FocusableProperty,false));
        var resultTemplate=new ControlTemplate(typeof(ListBoxItem));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);
        resultTemplate.VisualTree=presenter;
        resultItemStyle.Setters.Add(new Setter(Control.TemplateProperty,resultTemplate));
        output.ItemContainerStyle=resultItemStyle;
        ScrollViewer.SetHorizontalScrollBarVisibility(output,ScrollBarVisibility.Disabled);
        var actionNotice=new TextBlock{Foreground=B("#48E2B3"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,6),Visibility=Visibility.Collapsed};
        void Notice(string message,bool error=false){actionNotice.Text=message;actionNotice.Foreground=B(error?"#FFC43D":"#48E2B3");actionNotice.Visibility=Visibility.Visible;}
        Grid.SetColumn(right,1);root.Children.Add(right);DockPanel.SetDock(status,Dock.Top);
        var stop=new Button{Content=Loc.T("Mag.CancelSearch")};ActionIcon.Apply(stop, "IconStop", "PioneerDanger");stop.Click+=(_,_)=>cts?.Cancel();var actions=new WrapPanel{Margin=new Thickness(0,2,0,5)};DockPanel.SetDock(actions,Dock.Top);right.Children.Add(actions);right.Children.Add(status);DockPanel.SetDock(actionNotice,Dock.Top);right.Children.Add(actionNotice);actions.Children.Add(stop);var diagnostics=new Button{Content=Loc.T("Diagnostics.Title"),Margin=new Thickness(0,0,6,4),Padding=new Thickness(12,5,12,5)};diagnostics.Click+=(_,_)=>DiagnosticsWindow.Open(Window.GetWindow(this),"mag_planner");actions.Children.Add(diagnostics);
        Button Action(string title,Action action){var b=new Button{Content=title,Margin=new Thickness(0,0,6,4),Padding=new Thickness(12,5,12,5),IsEnabled=false};b.Click+=(_,_)=>{try{action();}catch(Exception ex){Notice(Loc.T("Mag.ActionFailed")+ex.Message,true);}};actions.Children.Add(b);return b;}
        var copy=Action(Loc.T("Mag.Copy"),()=>{Clipboard.SetText(exportText);Notice(Loc.T("Mag.RouteCopied"));});
        var save=Action(Loc.T("Mag.ExportTXT"),()=>{
            if(currentReport==null)return;
            var d=new SaveFileDialog{Filter=Loc.T("Mag.TextFileTxtTxt"),FileName=currentReport.FileName,DefaultExt=".txt",AddExtension=true};
            if(d.ShowDialog()==true){SafeUserExport.Write(d.FileName,exportText,new UTF8Encoding(true));Notice(Loc.T("Mag.RouteExported"));}
        });
        var print=Action(Loc.T("Mag.Print"),()=>{
            if(currentReport==null)return;
            var d=new PrintDialog();if(d.ShowDialog()!=true)return;
            var doc=currentReport.CreatePrintDocument(d.PrintableAreaWidth,d.PrintableAreaHeight);
            d.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator,"Pioneer Planner — "+currentReport.MagName);
            Notice(Loc.T("Mag.RouteSentToPrinter"));
        });
        var trackerHost=new Decorator { Visibility=Visibility.Collapsed };
        DockPanel.SetDock(trackerHost,Dock.Top);
        right.Children.Add(trackerHost);
        void ClearExport(){trackerHost.Child=null;trackerHost.Visibility=Visibility.Collapsed;obtained.Text="";if(autoShown){updatingPB=true;foreach(var cb in pbChecks)cb.IsChecked=false;updatingPB=false;autoShown=false;}exportText="";currentReport=null;actionNotice.Visibility=Visibility.Collapsed;copy.IsEnabled=save.IsEnabled=print.IsEnabled=false;}
        anyMag.Checked+=(_,_)=>ClearExport();anyMag.Unchecked+=(_,_)=>ClearExport();
        cls.SelectionChanged+=(_,_)=>ClearExport();sid.SelectionChanged+=(_,_)=>ClearExport();
        target.SelectionChanged+=(_,_)=>ClearExport();profile.SelectionChanged+=(_,_)=>ClearExport();full.Checked+=(_,_)=>ClearExport();full.Unchecked+=(_,_)=>ClearExport();
        right.Children.Add(output);
        var objective=root.Children[0];
        var objectiveGrid=new Grid{MaxWidth=1000,Margin=new Thickness(6)};objectiveGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});objectiveGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        objectiveGrid.ColumnDefinitions.Add(new ColumnDefinition());objectiveGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var second=new StackPanel{Margin=new Thickness(16,0,0,0)};
        int pbStart=left.Children.IndexOf(pbPanel)-1;
        while(left.Children.Count>pbStart){var element=left.Children[pbStart];left.Children.RemoveAt(pbStart);second.Children.Add(element);}
        ((ScrollViewer)objective).Content=null;objectiveGrid.Children.Add(left);Grid.SetColumn(second,1);objectiveGrid.Children.Add(second);((ScrollViewer)objective).Content=objectiveGrid;Grid.SetColumnSpan(objective,2);
        void Page(int page){resultPage=page==3;objective.Visibility=page==2?Visibility.Visible:Visibility.Collapsed;right.Visibility=page==3?Visibility.Visible:Visibility.Collapsed;Grid.SetColumn(right,page==3?0:1);Grid.SetColumnSpan(right,page==3?2:1);}
        var feedbackText=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=B("#FFC43D")};
        var feedback=new Border{Background=B("#152233"),BorderBrush=B("#304B60"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(10),Margin=new Thickness(0,8,0,0),Child=feedbackText,Visibility=Visibility.Collapsed};
        second.Children.Insert(second.Children.IndexOf(run)+1,feedback);
        void HideFeedback(){feedback.Visibility=Visibility.Collapsed;feedbackText.Text="";}
        void ShowFeedback(string message){feedbackText.Text=message;feedback.Visibility=Visibility.Visible;Page(2);}
        anyMag.Checked+=(_,_)=>HideFeedback();anyMag.Unchecked+=(_,_)=>HideFeedback();
        cls.SelectionChanged+=(_,_)=>HideFeedback();sid.SelectionChanged+=(_,_)=>HideFeedback();
        target.SelectionChanged+=(_,_)=>HideFeedback();profile.SelectionChanged+=(_,_)=>HideFeedback();full.Checked+=(_,_)=>HideFeedback();full.Unchecked+=(_,_)=>HideFeedback();advanced.Checked+=(_,_)=>HideFeedback();advanced.Unchecked+=(_,_)=>HideFeedback();
        foreach(var field in stats)field.TextChanged+=(_,_)=>HideFeedback();
        foreach(var box in pbChecks){box.Checked+=(_,_)=>HideFeedback();box.Unchecked+=(_,_)=>HideFeedback();}
        // Catalogue coverage is advisory, never a proof of impossibility.
        var coverage = new TextBlock { TextWrapping=TextWrapping.Wrap, Foreground=B("#9AB2C8"), Margin=new Thickness(0,5,0,8) };
        second.Children.Insert(second.Children.IndexOf(obtained)+1,coverage);
        var replayCoverage = new System.Collections.Generic.Dictionary<string,int[]?>(StringComparer.Ordinal);
        void RefreshPBCoverage()
        {
            try
            {
                if(target.SelectedItem is not Choice selected)return;
                bool manual=advanced.IsChecked==true;
                var goal=new int[4];
                bool valid=true;
                for(int k=0;manual&&k<4;k++)valid &= int.TryParse(stats[k].Text,out goal[k]) && goal[k]>=0 && goal[k]<=MaxMagLevel;
                bool free=anyMag.IsChecked==true;
                valid &= !manual || (goal[0]>=InitialMagLevel && goal.Sum()>=(free?InitialMagLevel+1:RareEvolutionLevel) && goal.Sum()<=MaxMagLevel);
                if(free&&!manual)goal=MagRecipeSelection.FreeGoal(full.IsChecked==true,profile.SelectedIndex);
                var owner=new MagPlanner.Character(cls.SelectedIndex,sid.SelectedIndex);
                var candidates=valid ? MagRecipeSelection.MatchingRecipes(free?-1:selected.Id,full.IsChecked==true,
                    profile.SelectedIndex,manual||free?goal:null,Array.Empty<int>(),free||transfers.IsChecked==true,null)
                    .Select(r=>{
                        string cacheKey=free?$"free:{owner.ClassIndex}:{owner.Section}:{r.Id}":r.Id;
                        if(!replayCoverage.TryGetValue(cacheKey,out var verified))
                        {
                            var replay=free?MagRecipeSelection.ReplayFreeForOwner(r,catalog,tables,owner):MagRecipeSelection.ReplayExact(r,catalog,tables);
                            verified=replay.Found?replay.Steps[^1].State.PB:null;
                            replayCoverage[cacheKey]=verified;
                        }
                        return verified;
                    }).OfType<int[]>().ToArray() : Array.Empty<int[]>();
                var wanted=autoShown?Array.Empty<int>():pbChecks.Select((box,index)=>(box,index)).Where(x=>x.box.IsChecked==true).Select(x=>x.index).ToArray();
                for(int i=0;i<pbChecks.Length;i++)
                {
                    int index=i;
                    var required=wanted.Append(index).Distinct().ToArray();
                    bool known=required.Length<=3 && candidates.Any(r=>required.All(r.Contains));
                    var color=known?"#48E2B3":wanted.Contains(index)?"#FFC43D":"#8394A8";
                    pbChecks[i].Content=new TextBlock{Text=pbNames[i]+(known?"  ✓":""),Foreground=B(color)};
                    var tip=PhotonTip(i);
                    if(tip.Content is StackPanel panel)panel.Children.Add(new TextBlock{Margin=new Thickness(0,8,0,0),TextWrapping=TextWrapping.Wrap,Foreground=B(color),Text=known?Loc.T("Mag.RecipeVerifiedByTheSimulatorForThese"):Loc.T("Mag.NoKnownRecipeForThisSelectionThis")});
                    pbChecks[i].ToolTip=tip;
                }
                int count=candidates.Count(r=>wanted.All(r.Contains));
                coverage.Text=Loc.T("Mag.VerifiedRecipeOrangeUnverifiedSelectionGreySelectable")+"\n"+Loc.T("Mag.VerifiedRecipesMatchingSelection")+count;
                if(count==0 && wanted.Length>0) coverage.Text+="\n"+Loc.T("Mag.NoVerifiedPresetRouteForThisSelection");
                coverage.Foreground=B(count==0 && wanted.Length>0?"#FFC43D":"#9AB2C8");
            }
            catch(Exception)
            {
                coverage.Text=Loc.T("Mag.CatalogueCoverageUnavailable");
                for(int i=0;i<pbChecks.Length;i++){pbChecks[i].Content=pbNames[i];pbChecks[i].ToolTip=PhotonTip(i);}
            }
        }
        anyMag.Checked+=(_,_)=>RefreshPBCoverage();anyMag.Unchecked+=(_,_)=>RefreshPBCoverage();
        cls.SelectionChanged+=(_,_)=>RefreshPBCoverage();sid.SelectionChanged+=(_,_)=>RefreshPBCoverage();
        target.SelectionChanged+=(_,_)=>RefreshPBCoverage();profile.SelectionChanged+=(_,_)=>RefreshPBCoverage();
        full.Checked+=(_,_)=>RefreshPBCoverage();full.Unchecked+=(_,_)=>RefreshPBCoverage();
        advanced.Checked+=(_,_)=>RefreshPBCoverage();advanced.Unchecked+=(_,_)=>RefreshPBCoverage();
        foreach(var field in stats)field.TextChanged+=(_,_)=>RefreshPBCoverage();
        foreach(var box in pbChecks){box.Checked+=(_,_)=>{if(!updatingPB)RefreshPBCoverage();};box.Unchecked+=(_,_)=>{if(!updatingPB)RefreshPBCoverage();};}
        transfers.Checked+=(_,_)=>{ClearExport();HideFeedback();RefreshPBCoverage();};transfers.Unchecked+=(_,_)=>{ClearExport();HideFeedback();RefreshPBCoverage();};
        transfers.Checked+=(_,_)=>UpdateConditions();
        transfers.Unchecked+=(_,_)=>UpdateConditions();
        foreach (var toggle in new[]{bank,shorter})
        {
            toggle.Checked+=(_,_)=>{ClearExport();HideFeedback();};
            toggle.Unchecked+=(_,_)=>{ClearExport();HideFeedback();};
        }
        clearPB.Click+=(_,_)=>RefreshPBCoverage();
        RefreshPBCoverage();
        Page(2);
        var backObjective=new Button{Content=Loc.T("Mag.Back"),Margin=new Thickness(0,0,6,4),Padding=new Thickness(12,5,12,5)};actions.Children.Insert(0,backObjective);backObjective.Click+=(_,_)=>{Page(2);RefreshPBCoverage();};stop.Visibility=Visibility.Collapsed;
        cancel.Click+=(_,_)=>cts?.Cancel();
        var store=new RouteProgressStore(profileRoot);
        var resumeButton=new Button { Margin=new Thickness(0,0,0,10), HorizontalContentAlignment=HorizontalAlignment.Left,
            Visibility=Visibility.Collapsed };
        ActionIcon.Apply(resumeButton,"IconOpen","PioneerPrimary");
        second.Children.Insert(0,resumeButton);
        void UpdateResume()
        {
            if (store.Current is not {} position) return;
            var end=position.Route.StateAt(position.Route.Total);
            string name=NameOf(catalog.GetProperty($"02{end.Form:X2}"));
            resumeButton.Content=new TextBlock { Text=Loc.F("Track.Resume",name,end.Level,position.Done,position.Route.Total),
                TextWrapping=TextWrapping.Wrap };
            resumeButton.Visibility=Visibility.Visible;
        }
        try { store.Load(catalog,tables); UpdateResume(); }
        catch (Exception ex)
        {
            second.Children.Insert(0,new TextBlock { Text=Loc.T("Track.Invalid"), ToolTip=ex.Message,
                TextWrapping=TextWrapping.Wrap, Foreground=B("#FFBD88"), Margin=new Thickness(0,0,0,10) });
        }
        resumeButton.Click+=(_,_)=>{
            if (closed || cts!=null || store.Current is not {} saved) return;
            HideFeedback(); ClearExport(); output.Items.Clear(); status.Text="";
            try { Page(3); Render(saved.Route,true,false); }
            catch(Exception ex) { ClearExport(); output.Items.Clear(); ShowFeedback(Loc.T("Track.Failed")+" "+ex.Message); }
        };
        void Render(RouteProgress progress,bool resume,bool automatic)
        {
            var pair=progress.Plan;
            var result=pair.Route;
            var ch=pair.Owner;
            var cfg=progress.Context;
            bool free=cfg.Free,manual=cfg.Manual,preferPrimary=cfg.PreferPrimary,useBank=cfg.Bank;
            var chosenOwner=cfg.Primary;
            string supply=Loc.T("Mag.AllFeedingItemsAllowedCheckAvailabilityIn");
            var last=result.Steps[^1].State;
            bool lateRoute=preferPrimary && MagLateTransfer.UsesPrimary(result,chosenOwner,last.Form);
            string? lateNote=preferPrimary?Loc.T(lateRoute?"Mag.LateTransferVerified":"Mag.LateTransferFallback"):null;
            string finalName=NameOf(catalog.GetProperty($"02{last.Form:X2}"));
            string modeLabel=free?Loc.T("Mag.FreeEvolution"):manual?Loc.T("Mag.TargetMagAdvancedMode"):Loc.T("Mag.TargetMagPresetRoute");
            string StatLine(MagSimulator state)=>string.Join(" / ",keys.Select((k,i)=>k+" "+state.Stats[i] / StatScale));
            string OwnerName(MagPlanner.Character person)=>classes[person.ClassIndex]+" / "+sectionNames[person.Section];
            string[] finalPB=last.PB.Select(p=>pbNames[p]).ToArray();
            string PbText(string[] names)=>names.Length==0?Loc.T("Mag.None"):string.Join(", ",names);
            if(!resume && automatic){updatingPB=true;foreach(var entry in pbChecks.Select((box,index)=>(box,index)))entry.box.IsChecked=last.PB.Contains(entry.index);updatingPB=false;autoShown=true;}
            if (!resume) obtained.Text=Loc.T("Mag.ObtainedPB")+PbText(finalPB)+(autoShown?Loc.T("Mag.Automatic"):"");
            if(!resume && !manual){for(int k=0;k<4;k++)stats[k].Text=(last.Stats[k] / StatScale).ToString();}
            var report=new MagRouteReport(finalName,last.Level,Loc.Language=="fr");
            string bankText=Loc.T(useBank ? "Mag.BankOn" : "Mag.BankOff");
            if (pair.ExtraFeeds>0) bankText+=" "+Loc.F("Mag.BankExtra",pair.ExtraFeeds);
            if (pair.Replaced) bankText+=" "+Loc.T("Mag.BankAlternative");
            if (pair.Comparison is { } check)
            {
                var other=check.Rounded.Steps[^1].State;
                if (!useBank)
                    bankText+=" "+(check.SameGoal ? Loc.T("Mag.BankSame") :
                        Loc.F("Mag.BankChanged",NameOf(catalog.GetProperty($"02{other.Form:X2}")),other.Level,
                            StatLine(other),PbText(other.PB.Select(p=>pbNames[p]).ToArray())));
                if (check.FirstDifference>0) bankText+=" "+Loc.F("Mag.BankDivergence",check.FirstDifference);
            }
            if (pair.Comparison==null && cfg.Divergence>0) bankText+=" "+Loc.F("Mag.BankDivergence",cfg.Divergence);
            if (cfg.Shorter) modeLabel+=" · "+Loc.T("Mag.FewerItems");
            report.AddSummary(modeLabel);
            report.AddSummary(bankText);
            if(lateNote!=null)report.AddSummary(lateNote);
            report.AddSummary(!manual&&!free?Loc.T("Mag.PresetRouteVerifiedBySimulator"):Loc.T("Mag.RouteFound")+result.Examined+Loc.T("Mag.Trials"));
            report.AddSummary(Loc.T("Mag.FinalStats")+StatLine(last));
            report.AddSummary("Photon Blasts : "+PbText(finalPB));
            report.AddSummary(Loc.T("Mag.ItemsConsumed")+result.Steps.Length);
            var route=MagRouteAnalysis.Summarize(result,ch);
            int transferCount=progress.Runs.Count(r=>r.Transfer),switches=route.ItemChanges;
            report.AddSummary(Loc.T("Mag.Transfers")+transferCount+"  |  "+Loc.T("Mag.ItemChanges")+switches);
            string cost=Loc.T("Mag.EstimatedBaseCost")+route.BaseCost.ToString("N0")+" Mesetas";
            report.AddSummary(cost);
            report.AddSummary(supply);
            var shopping=route.Shopping.Select(item=>(Name:NameOf(catalog.GetProperty(foods[item.Food])),Count:item.Count)).ToArray();
            foreach(var item in shopping)report.AddShopping(item.Count+" × "+item.Name);
            var summary=new StackPanel();
            summary.Children.Add(new TextBlock{Text=finalName+" — Lv "+last.Level,Foreground=B("#54D5EC"),FontSize=23,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
            summary.Children.Add(new TextBlock{Text=modeLabel,Foreground=B("#A3BBD0"),Margin=new Thickness(0,2,0,5),TextWrapping=TextWrapping.Wrap});
            var finalStats=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};
            for(int k=0;k<4;k++){
                var cell=new StackPanel();cell.Children.Add(new TextBlock{Text=keys[k],Foreground=B(statColors[k])});cell.Children.Add(new TextBlock{Text=(last.Stats[k] / StatScale).ToString(),Foreground=B(statColors[k]),FontSize=22,FontWeight=FontWeights.SemiBold});
                finalStats.Children.Add(new Border{Background=B("#101C2B"),CornerRadius=new CornerRadius(6),Margin=new Thickness(k==0?0:3,0,k==3?0:3,0),Padding=new Thickness(9,4,9,4),Child=cell});
            }
            summary.Children.Add(finalStats);
            summary.Children.Add(new TextBlock{Text=bankText,Foreground=B(!useBank && pair.Comparison is { SameGoal:false } ? "#FF996E" : "#EBC886"),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,6,0,3)});
            summary.Children.Add(new TextBlock{Text=Loc.F("Mag.StartSyncModelNotice", InitialMagSynchro),Foreground=B("#EBC886"),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,0,0,3)});
            if(lateNote!=null)summary.Children.Add(new TextBlock{Text=lateNote,Foreground=B(lateRoute?"#48E2B3":"#FFC43D"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,4)});
            summary.Children.Add(new TextBlock{Text="Photon Blasts : "+PbText(finalPB),Foreground=B("#54D5EC"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,3)});
            summary.Children.Add(new TextBlock{Text=result.Steps.Length+Loc.T("Mag.Items")+transferCount+Loc.T("Mag.TransferS")+switches+Loc.T("Mag.ItemChangeS"),Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap});
            summary.Children.Add(new TextBlock{Text=cost,Foreground=B("#A3BBD0"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,0)});
            summary.Children.Add(new TextBlock{Text=(!manual&&!free?Loc.T("Mag.PresetRouteVerifiedBySimulator"):Loc.T("Mag.RouteFound")+result.Examined+Loc.T("Mag.Trials")),Foreground=B("#A3BBD0"),FontSize=11,Margin=new Thickness(0,3,0,0),TextWrapping=TextWrapping.Wrap});
            summary.Children.Add(new TextBlock{Text=supply,Foreground=B("#A3BBD0"),TextWrapping=TextWrapping.Wrap,FontSize=11,Margin=new Thickness(0,3,0,0)});
            output.Items.Add(new Border{Background=B("#152233"),CornerRadius=new CornerRadius(8),Padding=new Thickness(10),Margin=new Thickness(0,0,0,6),Child=summary});
            var shopPanel=new StackPanel();shopPanel.Children.Add(new TextBlock{Text=Loc.T("Track.All"),Foreground=B("#54D5EC"),FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
            var shopItems=new WrapPanel();foreach(var item in shopping)shopItems.Children.Add(new Border{Background=B("#203348"),CornerRadius=new CornerRadius(5),Padding=new Thickness(8,4,8,4),Margin=new Thickness(0,0,5,3),Child=new TextBlock{Text=item.Count+" × "+item.Name,Foreground=Brushes.White}});
            shopPanel.Children.Add(shopItems);output.Items.Add(new Border{Background=B("#152233"),CornerRadius=new CornerRadius(8),Padding=new Thickness(9),Margin=new Thickness(0,0,0,5),Child=shopPanel});
            output.Items.Add(new TextBlock{Text=Loc.T("Mag.RouteSteps"),FontSize=17,FontWeight=FontWeights.SemiBold,Foreground=B("#54D5EC"),Margin=new Thickness(0,5,0,3)});
            var rows=new List<Border>();
            var markers=new List<TextBlock>();
            int stepNumber=0;
            foreach (var group in progress.Runs)
            {
                int cursor=group.Start,j=group.End-1;
                var before=progress.StateAt(cursor);
                var feeder=group.Feeder;
                if(cursor==0 || group.Transfer){
                    var header=new TextBlock{FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White};
                    void AddCharacter(MagPlanner.Character person){header.Inlines.Add(new Run(classes[person.ClassIndex]+" / "));header.Inlines.Add(new InlineUIContainer(SectionIdIcon.Badge(sectionNames[person.Section])){BaselineAlignment=BaselineAlignment.Center});}
                    string ownerText;
                    if(cursor>0){var previous=result.Steps[cursor-1].Feeder??ch;header.Inlines.Add(new Run(Loc.T("Mag.TRANSFER")){Foreground=B("#E5B65A")});AddCharacter(previous);header.Inlines.Add(new Run(" → "));ownerText=Loc.T("Mag.TRANSFER2")+"Lv "+before.Level+" | "+OwnerName(previous)+" → "+OwnerName(feeder);}
                    else{header.Inlines.Add(new Run(Loc.T("Mag.Character")));ownerText=Loc.T("Mag.Character")+OwnerName(feeder);}
                    AddCharacter(feeder);if(cursor>0)header.Inlines.Add(new Run("  · Lv "+before.Level){Foreground=B("#E5B65A")});output.Items.Add(new Border{Background=B("#203348"),CornerRadius=new CornerRadius(6),Padding=new Thickness(8),Margin=new Thickness(0,5,0,3),Child=header});report.AddNotice(ownerText);
                }
                var m=result.Steps[j].State;
                string FormName(MagSimulator state)=>NameOf(catalog.GetProperty($"02{state.Form:X2}"));
                string formLabel=before.Form==m.Form?FormName(m):FormName(before)+" → "+FormName(m);
                var gained=m.PB.Except(before.PB).Select(p=>pbNames[p]).ToArray();
                string levelLabel=$"Lv {before.Level} → {m.Level}";
                string foodLabel=$"{j-cursor+1} × {NameOf(catalog.GetProperty(foods[result.Steps[cursor].Food]))}";
                var checkpoints=new List<string>();
                for(int k=cursor;k<=j;k++){
                    var previous=k==cursor?before:result.Steps[k-1].State;
                    var state=result.Steps[k].State;
                    var newPB=state.PB.Except(previous.PB).Select(p=>pbNames[p]).ToArray();
                    if(previous.Form==state.Form&&newPB.Length==0&&!MagRouteAnalysis.IsMilestone(previous.Level,state.Level))continue;
                    string checkpointLevel=previous.Level==state.Level?"Lv "+state.Level:$"Lv {previous.Level} → {state.Level}";
                    string evolution=previous.Form==state.Form?FormName(state):FormName(previous)+" → "+FormName(state);
                    checkpoints.Add(Loc.T("Mag.After")+(k-cursor+1)+Loc.T("Mag.ItemS")+checkpointLevel+" | "+evolution+" | "+StatLine(state)+(newPB.Length>0?" | PB: "+string.Join(", ",newPB):""));
                }
                stepNumber++;
                string title=$"{stepNumber:00}. {levelLabel} | {foodLabel}";
                string details=formLabel+" | "+StatLine(m)+(gained.Length>0?" | PB: "+string.Join(", ",gained):"");
                report.AddStep(title,details,checkpoints);
                var card=new Grid();card.ColumnDefinitions.Add(new(){Width=new GridLength(30)});card.ColumnDefinitions.Add(new(){Width=new GridLength(150)});card.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});card.ColumnDefinitions.Add(new(){Width=new GridLength(164)});
                var number=new TextBlock{Text=stepNumber.ToString("00"),Foreground=B("#A3BBD0"),FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};card.Children.Add(number);
                var level=new StackPanel();level.Children.Add(new TextBlock{Text=levelLabel,Foreground=B("#54D5EC"),FontSize=14});level.Children.Add(new TextBlock{Text=formLabel,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap});if(gained.Length>0)level.Children.Add(new TextBlock{Text="PB: "+string.Join(", ",gained),Foreground=B("#54D5EC"),TextWrapping=TextWrapping.Wrap});Grid.SetColumn(level,1);card.Children.Add(level);
                var foodText=new TextBlock{Text=foodLabel,Foreground=Brushes.White,FontSize=14,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8,0,8,0)};Grid.SetColumn(foodText,2);card.Children.Add(foodText);
                var line=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,VerticalAlignment=VerticalAlignment.Center};for(int k=0;k<4;k++)line.Children.Add(new TextBlock{Text=$"{keys[k]} {m.Stats[k] / StatScale}",Foreground=B(statColors[k])});Grid.SetColumn(line,3);card.Children.Add(line);
                var stepPanel=new StackPanel();stepPanel.Children.Add(card);
                if(checkpoints.Count>0){
                    var points=new StackPanel{Margin=new Thickness(30,4,0,0)};
                    points.Children.Add(new TextBlock{Text=Loc.T("Mag.Checkpoints"),Foreground=B("#A3BBD0"),FontWeight=FontWeights.SemiBold,FontSize=11});
                    foreach(var checkpoint in checkpoints)points.Children.Add(new TextBlock{Text=checkpoint,Foreground=B("#54D5EC"),FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,0)});
                    stepPanel.Children.Add(points);
                }
                var row=new Border{CornerRadius=new CornerRadius(6),Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,2,0,2),Child=stepPanel};
                markers.Add(number);
                rows.Add(row);
                output.Items.Add(row);
                if(!MagRouteAnalysis.IsPermanentRare(before.Form)&&MagRouteAnalysis.IsPermanentRare(m.Form)&&m.Level>=RareEvolutionLevel){
                    string freeTitle=Loc.T(useBank ? "Mag.Evolution" : "Mag.RareEvolutionObtainedAnyCharacter");
                    string freeNote=useBank ? Loc.T("Mag.AfterRareBank") : lateRoute && feeder!=chosenOwner ? Loc.F("Mag.ReturnToPrimary",OwnerName(chosenOwner)) : Loc.T("Mag.AnyClassAndSectionIDCanNow");
                    var freePanel=new StackPanel();freePanel.Children.Add(new TextBlock{Text=freeTitle,Foreground=B("#48E2B3"),FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});freePanel.Children.Add(new TextBlock{Text=freeNote,Foreground=B("#A3BBD0"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)});
                    output.Items.Add(new Border{Background=B("#203348"),CornerRadius=new CornerRadius(6),Padding=new Thickness(8),Margin=new Thickness(0,5,0,3),Child=freePanel});report.AddNotice(freeTitle+" — "+freeNote);
                }

            }
            currentReport=report;exportText=report.ToText();copy.IsEnabled=save.IsEnabled=print.IsEnabled=true;
            var tracker=new RouteTracker(progress,store,
                id=>NameOf(catalog.GetProperty(foods[id])),id=>NameOf(catalog.GetProperty($"02{id:X2}")),
                output,rows.ToArray(),markers.ToArray(),UpdateResume);
            trackerHost.Child=tracker;
            trackerHost.Visibility=Visibility.Visible;
            if (resume || store.Current is {} tracked && tracked.Route.SameRoute(progress)) tracker.Locate();
            else if(output.Items.Count>0)output.ScrollIntoView(output.Items[0]);
        }
        run.Click+=async (_,_)=>{if(closed || cts!=null || target.SelectedItem is not Choice choice)return;HideFeedback();bool free=anyMag.IsChecked==true;bool manual=advanced.IsChecked==true;var goal=new int[4];for(int i=0;manual&&i<4;i++)if(!int.TryParse(stats[i].Text,out goal[i])||goal[i]<0||goal[i]>MaxMagLevel){ShowFeedback(Loc.T("Mag.InvalidStats"));return;}if(manual&&(goal[0]<InitialMagLevel||goal.Sum()<(free?InitialMagLevel+1:RareEvolutionLevel)||goal.Sum()>MaxMagLevel)){ShowFeedback(free?Loc.T("Mag.MinimumDEF5TotalBetween6And"):Loc.T("Mag.MinimumDEF5TotalBetween100And"));return;}
            int[] wanted=autoShown?Array.Empty<int>():pbChecks.Select((x,i)=>(x,i)).Where(z=>z.x.IsChecked==true).Select(z=>z.i).ToArray();
            bool allowTransfers=transfers.IsChecked==true;
            int orientation=profile.SelectedIndex;
            bool extend=full.IsChecked==true;
            if(free&&!manual)goal=MagRecipeSelection.FreeGoal(extend,orientation);
            int c=cls.SelectedIndex,s=sid.SelectedIndex;
            var chosenOwner=new MagPlanner.Character(c,s);
            int[]? allowed=null;
            int mode=shorter.IsChecked==true ? 2 : 0;
            bool useBank = !free && allowTransfers && bank.IsChecked==true;
            bool preferPrimary=_preferPrimary && !free && manual;
            void RecordDiagnostic(string outcome, MagPlanner.Result? result=null, Exception? ex=null) =>
                LocalDiagnostics.Record(() => LocalDiagnostics.Planner(choice.Id,free,manual,extend,orientation,goal,wanted,c,s,allowTransfers,preferPrimary,allowed,mode,outcome,result,ex));
            var operation = session.Begin(Calculation.Planner);
            if (operation == null) { ShowFeedback(Loc.T("Nav.Busy")); return; }
            cts = operation;
            var token = operation.Token;
            try
            {
                ClearExport();
                bank.IsEnabled=shorter.IsEnabled=pbPanel.IsEnabled=transfers.IsEnabled=run.IsEnabled=freeOwnerPanel.IsEnabled=false;
                anyMag.IsEnabled=target.IsEnabled=advanced.IsEnabled=options.IsEnabled=false;
                profile.IsEnabled=full.IsEnabled=backObjective.IsEnabled=false;
                cancel.IsEnabled=stop.IsEnabled=true;
                Page(3);
                stop.Visibility=Visibility.Visible;
                output.Items.Clear();
                status.Text=Loc.T("Mag.Searching");
                var pair=await Task.Run(()=>{
                var found=free?MagRecipeSelection.FindFree(catalog,tables,goal,wanted,chosenOwner,allowed,mode,token):preferPrimary?MagLateTransfer.Find(catalog,tables,choice.Id,goal,wanted,chosenOwner,allowTransfers,allowed,mode,token):manual?MagRecipeSelection.FindAdvanced(catalog,tables,choice.Id,goal,wanted,allowTransfers,allowed,mode,token):MagRecipeSelection.Find(catalog,tables,choice.Id,extend,orientation,wanted,allowTransfers,allowed,mode,token);
                var improved = free ? (MagRareTail.ImproveFree(found.Item1,found.Item2,catalog,tables,goal,wanted,allowed,mode,token),found.Item2)
                    : MagRareTail.ImproveRare(found.Item1,found.Item2,catalog,tables,choice.Id,wanted,chosenOwner,preferPrimary,allowTransfers,allowed,mode,token);
                return MagBankReplay.Select(improved.Item1,improved.Item2,catalog,tables,useBank,preferPrimary,chosenOwner,allowed,mode,token);
            },token);if(closed)return;var result=pair.Route;var ch=pair.Owner;
            token.ThrowIfCancellationRequested();
            bool exact=MagRouteAnalysis.Matches(result,ch,chosenOwner,choice.Id,free,manual,extend,goal,wanted);
            if(!exact){
                RecordDiagnostic("no_exact_route",result);
                ClearExport();output.Items.Clear();status.Text="";
                string message=manual||free?Loc.T("Mag.NoExactRouteFoundSearchIsBounded"):Loc.T("Mag.NoPresetRouteMatchesTheseCriteriaThis");
                if(useBank && pair.Comparison != null) message=Loc.T("Mag.BankFailed");
                if(wanted.Length>0)message+= "\n"+Loc.T("Mag.RequestedPhotonBlasts")+string.Join(", ",wanted.Select(p=>pbNames[p]));
                if(manual||free)message+="\n"+Loc.T("Mag.RequestedStats")+string.Join(" / ",goal);
                ShowFeedback(message);return;
            }
            status.Text="";
            var context=new RouteContext(useBank,free,manual,mode==2,preferPrimary,chosenOwner,pair.Replaced,pair.ExtraFeeds,pair.Comparison?.FirstDifference??0);
            Render(new RouteProgress(pair,context),false,wanted.Length==0);
            RecordDiagnostic("success",result);
            }
            catch(OperationCanceledException)
            {
                if(closed)return;
                RecordDiagnostic("cancelled");
                ClearExport(); output.Items.Clear(); ShowFeedback(Loc.T("Mag.SearchCancelled"));
            }
            catch(Exception ex)
            {
                if(closed)return;
                RecordDiagnostic("error",ex:ex);
                ClearExport(); output.Items.Clear(); ShowFeedback(Loc.T("Mag.SearchError")+ex.Message);
            }
            finally
            {
                cts=null;
                session.Finish(operation);
                if(!closed)
                {
                    bank.IsEnabled=shorter.IsEnabled=pbPanel.IsEnabled=transfers.IsEnabled=run.IsEnabled=freeOwnerPanel.IsEnabled=true;
                    anyMag.IsEnabled=target.IsEnabled=advanced.IsEnabled=options.IsEnabled=true;
                    profile.IsEnabled=full.IsEnabled=backObjective.IsEnabled=true;
                    cancel.IsEnabled=stop.IsEnabled=false;
                    stop.Visibility=Visibility.Collapsed;
                }
            }
        };
    }
}
