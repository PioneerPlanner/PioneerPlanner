using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using static PioneerPlanner.Services.GameConstants;

namespace PioneerPlanner.Views;

internal sealed class RouteTracker : Border
{
    private readonly TextBlock title=Label(16,true), totals=Label(13,true), owner=Label(13,true),
        state=Label(13), evolution=Label(13), remaining=Label(12), notice=Label(12);
    private readonly ProgressBar bar=new() { Height=7, Margin=new Thickness(0,6,0,6) };
    private readonly TextBlock limit=Label(13);
    private readonly TextBox quantity=new() { Width=62,MaxLength=5,Padding=new Thickness(5,4,5,4),
        VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center, Margin=new Thickness(5,0,4,0) };
    private readonly Button minus,one,three,apply,finish,undo,reset,locate;
    private readonly Stack<int> history=new();
    private readonly RouteProgress route;
    private readonly RouteProgressStore store;
    private readonly Func<int,string> foodName,formName;
    private readonly ListBox output;
    private readonly Border[] rows;
    private readonly TextBlock[] markers;
    private int done,index;

    private static Brush Ink(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    private static TextBlock Label(double size,bool bold=false) => new() { Foreground=Ink("#C4D8EB"),FontSize=size,
        FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping=TextWrapping.Wrap };
    private static string Feeder(MagPlanner.Character who) => Classes[who.ClassIndex]+" / "+Sections[who.Section];

    internal RouteTracker(RouteProgress route, RouteProgressStore store, Func<int,string> foodName,Func<int,string> formName,
        ListBox output,Border[] rows,TextBlock[] markers,Action saved)
    {
        this.route=route; this.store=store; this.foodName=foodName; this.formName=formName;
        this.output=output; this.rows=rows; this.markers=markers;
        if (store.Current is {} position && route.SameRoute(position.Route)) done=position.Done;
        Background=Ink("#142B40"); BorderBrush=Ink("#30607A"); BorderThickness=new Thickness(1);
        Margin=new Thickness(0,0,0,7); Padding=new Thickness(12,9,12,8); CornerRadius=new CornerRadius(8);
        var body=new StackPanel();
        Child=body;
        var top=new DockPanel();
        DockPanel.SetDock(totals,Dock.Right);
        totals.Margin=new Thickness(14,2,0,0); totals.Foreground=Ink("#F4FAFF");
        top.Children.Add(totals); top.Children.Add(title);
        bar.Maximum=route.Total; bar.Foreground=Ink("#63D8F0"); bar.Background=Ink("#30485C");
        System.Windows.Automation.AutomationProperties.SetName(bar,Loc.T("Track.Progress"));
        body.Children.Add(top); body.Children.Add(bar);
        var info=new Grid();
        info.ColumnDefinitions.Add(new ColumnDefinition()); info.ColumnDefinitions.Add(new ColumnDefinition());
        var next=new StackPanel { Margin=new Thickness(0,0,12,0) };
        next.Children.Add(owner); next.Children.Add(evolution);
        info.Children.Add(next); Grid.SetColumn(state,1); info.Children.Add(state);
        body.Children.Add(info);
        var controls=new WrapPanel { Margin=new Thickness(0,7,0,0) };
        body.Children.Add(controls);
        Button Add(string text,Action click,string? hint=null)
        {
            var b=new Button { Content=text,Padding=new Thickness(9,4,9,4),Margin=new Thickness(0,0,5,4),MinHeight=31 };
            if (hint!=null) { b.ToolTip=hint; System.Windows.Automation.AutomationProperties.SetName(b,hint); }
            b.Click+=(_,_)=>{ if (b.IsEnabled) click(); };
            controls.Children.Add(b);
            return b;
        }
        void Move(int value,bool backwards=false,bool restart=false)
        {
            if (value==done || value<0 || value>route.Total) return;
            bool replace=store.Current!=null && !route.SameRoute(store.Current.Route);
            if (replace && !MainWindow.Confirm(Window.GetWindow(this),"Track.Replace")) return;
            if (restart && !MainWindow.Confirm(Window.GetWindow(this),"Track.ResetConfirm")) return;
            try { store.Save(route,value,replace); }
            catch(Exception ex)
            {
                notice.Text=Loc.T("Track.Failed")+" "+ex.Message;
                notice.Foreground=Ink("#FFAB96");
                return;
            }
            if (backwards) history.Pop(); else history.Push(done);
            int old=index;
            done=value;
            Update();
            saved();
            if (old!=index) Locate();
        }
        minus=Add("−1",()=>Move(done-1),Loc.T("Track.Minus"));
        one=Add("+1",()=>Move(done+1),Loc.T("Track.One"));
        three=Add("+3",()=>Move(done+3),Loc.T("Track.Three"));
        three.SetResourceReference(StyleProperty,"PioneerPrimary");
        var caption=Label(13);
        caption.Text=Loc.T("Track.Given"); caption.Margin=new Thickness(6,6,0,4);
        controls.Children.Add(caption);
        NumericInput.Attach(quantity); quantity.MinHeight=31; quantity.Margin=new Thickness(5,0,5,4);
        System.Windows.Automation.AutomationProperties.SetName(quantity,caption.Text);
        controls.Children.Add(quantity);
        limit.Margin=new Thickness(0,6,7,4);
        controls.Children.Add(limit);
        apply=Add(Loc.T("Track.Apply"),()=>{ if (TryQuantity(out int value)) Move(value); });
        quantity.TextChanged+=(_,_)=>{
            apply.IsEnabled=TryQuantity(out _);
            bool invalid=index<route.Runs.Length && (!int.TryParse(quantity.Text,out int n) || n<0 || n>route.Runs[index].Count);
            limit.Foreground=Ink(invalid?"#FFAB96":"#C4D8EB");
            limit.Text=index>=route.Runs.Length ? "" : invalid ? "0 – "+route.Runs[index].Count : "/ "+route.Runs[index].Count;
        };
        quantity.KeyDown+=(_,e)=>{
            if (e.Key==System.Windows.Input.Key.Enter && TryQuantity(out int value)) { e.Handled=true; Move(value); }
        };
        finish=Add(Loc.T("Track.Finish"),()=>Move(route.Runs[index].End));
        ActionIcon.Apply(finish,"IconCheck");
        undo=Add(Loc.T("Track.Undo"),()=>Move(history.Peek(),true));
        locate=Add(Loc.T("Track.Locate"),Locate);
        reset=Add(Loc.T("Track.Reset"),()=>Move(0,restart:true));
        remaining.Margin=new Thickness(0,2,0,2);
        body.Children.Add(remaining); body.Children.Add(notice);
        Update();
    }

    private bool TryQuantity(out int result)
    {
        result=done;
        if (index>=route.Runs.Length || !int.TryParse(quantity.Text,out int n) || n<0 || n>route.Runs[index].Count) return false;
        result=route.Runs[index].Start+n;
        return result!=done;
    }

    internal void Locate() => output.ScrollIntoView(rows[Math.Min(index,rows.Length-1)]);

    private void Update()
    {
        bool complete=done==route.Total;
        index=route.IndexAt(done);
        bar.Value=done;
        var last=route.StateAt(route.Total);
        string goal=formName(last.Form)+" · "+Loc.F("Optimizer.AtLevel",last.Level);
        totals.Text=Loc.F("Track.Total",done,route.Total,100.0*done/route.Total);
        title.Foreground=Ink(complete?"#65E0B1":"#63D8F0");
        var current=route.StateAt(done);
        state.Text=Loc.F("Track.Expected",formName(current.Form),current.Level)+"\n"+
            string.Join("   ",StatKeys.Select((key,i)=>key+" "+current.Stats[i]/StatScale));
        if (complete)
        {
            title.Text=Loc.F("Track.Done",goal);
            owner.Text=Loc.T("Track.Complete"); owner.Foreground=Ink("#65E0B1");
            evolution.Text="";
            remaining.Text="Photon Blasts · "+(current.PB.Length==0?Loc.T("Mag.None"):string.Join(", ",current.PB.Select(p=>PhotonBlastNames[p])));
            quantity.Text=""; limit.Text=""; remaining.ToolTip=null;
        }
        else
        {
            var group=route.Runs[index];
            int left=group.End-done;
            title.Text=Loc.F("Track.Next",index+1,rows.Length,left,foodName(group.Food))+"   ·   "+goal;
            bool transfer=group.Transfer && done==group.Start;
            owner.Foreground=Ink(transfer?"#FFD080":"#EAF4FF");
            owner.Text=group.AnyOwner ? Loc.T("Track.Any") :
                (transfer ? Loc.T("Mag.TRANSFER") : Loc.T("Mag.Character"))+Feeder(group.Feeder);
            if (!group.AnyOwner) owner.Text+=" · "+Loc.T(route.Context.Bank?"Track.Bank":"Track.Direct");
            if (route.NextEvolution(done) is int at)
            {
                var after=route.StateAt(at);
                var gained=after.PB.Except(route.StateAt(at-1).PB).Select(p=>PhotonBlastNames[p]).ToArray();
                evolution.Text=Loc.F("Track.Evolution",formName(after.Form),at-done)+
                    (gained.Length==0 ? "" : " · PB "+string.Join(", ",gained));
            }
            else evolution.Text=Loc.T("Track.Stable");
            var list=route.Remaining(done);
            int cost=list.Sum(item=>item.Count*FoodPrices[item.Food]);
            var wait=route.WaitAt(done);
            remaining.Text=Loc.T("Track.Left")+"  "+string.Join("  ·  ",list.Select(item=>item.Count+" × "+foodName(item.Food)))+
                "   |   "+Loc.F("Track.Cost",cost)+"   |   "+Loc.F("Track.Wait",(int)wait.TotalHours,wait.Minutes,wait.Seconds);
            remaining.ToolTip=Loc.T("Track.Timing");
            limit.Text="/ "+group.Count;
            limit.Foreground=Ink("#C4D8EB");
            quantity.Text=(done-group.Start).ToString();
            quantity.ToolTip=Loc.F("Track.Quantity",group.Count);
        }
        bool active=store.Current!=null && route.SameRoute(store.Current.Route);
        notice.Foreground=Ink(active?"#7BE0BE":"#BBCEE0");
        notice.Text=Loc.T(active?"Track.Saved":"Track.Auto");
        minus.IsEnabled=reset.IsEnabled=done>0;
        undo.IsEnabled=history.Count>0;
        quantity.IsEnabled=one.IsEnabled=finish.IsEnabled=!complete;
        apply.IsEnabled=false;
        three.IsEnabled=!complete && route.Runs[index].End-done>=3;
        for (int i=0;i<rows.Length;i++)
        {
            bool now=i==index;
            markers[i].Text=i<index?"✓":(i+1).ToString("00");
            markers[i].Foreground=Ink(now?"#63D8F0":i<index?"#65E0B1":"#A3BBD0");
            rows[i].BorderBrush=now?Ink("#63D8F0"):Brushes.Transparent;
            rows[i].BorderThickness=new Thickness(1);
            rows[i].Background=Ink(now?"#1E4056":i<index?"#142D33":i%2==0?"#152233":"#162637");
        }
    }
}
