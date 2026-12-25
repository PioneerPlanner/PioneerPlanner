using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void RouteTrackerWindowTests(MagRecipe recipe,JsonElement catalog,JsonElement tables)
    {
        Run("MAG tracking: WPF resume, partial input, batch boundary, correction and undo",()=>
        {
            InTemporaryRoster(root=>{
                var store=new RouteProgressStore(root);
                store.Load(catalog,tables);
                store.Save(TrackRecipe(recipe,catalog,tables),113);
                var session=new ToolSession();
                var planner=new MagPlannerView(catalog,tables,session,root);
                var host=new Window { Width=1000,Height=680,ShowActivated=false,ShowInTaskbar=false,Content=planner };
                try
                {
                    host.Show();
                    host.UpdateLayout();
                    var grid=(Grid)planner.Content;
                    var objective=(Grid)((ScrollViewer)grid.Children[0]).Content;
                    var resume=(Button)((StackPanel)objective.Children[1]).Children[0];
                    Check(resume.IsVisible,"No resume button");
                    resume.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    host.UpdateLayout();
                    var tracker=(RouteTracker)grid.Children.OfType<DockPanel>().Single().Children.OfType<Decorator>()
                        .Single(x=>x.Child is RouteTracker).Child;
                    T Field<T>(string name)=>(T)typeof(RouteTracker).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(tracker)!;
                    void Click(string name)
                    {
                        var button=Field<Button>(name);
                        Check(button.IsEnabled,"Blocked "+name);
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    var input=Field<TextBox>("quantity");
                    Check(planner.VisibleReport?.Level==100 && session.Running==null && input.Text=="100" &&
                        Field<ProgressBar>("bar").Value==113 && tracker.ActualHeight>0,"Wrong resume state or search restarted");
                    var report=planner.VisibleReport!.ToText();
                    Click("three");
                    Check(input.Text=="103","Batch not applied");
                    input.Text="216";
                    Check(!Field<Button>("apply").IsEnabled,"Skipped a step");
                    input.Text="214";
                    Click("apply");
                    Check(!Field<Button>("three").IsEnabled,"Batch can cross boundary");
                    Click("finish");
                    Check(input.Text=="0" && Field<ProgressBar>("bar").Value==228,"Did not advance");
                    Click("undo");
                    Check(input.Text=="214","Undo failed");
                    Click("minus");
                    store.Load(catalog,tables);
                    Check(store.Current?.Done==226 && input.Text=="213" && planner.VisibleReport.ToText()==report,
                        "Wrong persistent count or full report changed");
                }
                finally { planner.Stop(); host.Close(); }
            });
        });
    }
}
