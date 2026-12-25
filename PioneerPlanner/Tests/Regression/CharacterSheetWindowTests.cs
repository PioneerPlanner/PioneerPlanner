using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Models;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void CharacterSheetWindowTests()
    {
        Run("Character: WPF material edits, obsolete plan and saved-profile optimizer handoff", () =>
        {
            static T Field<T>(object instance,string name) =>
                (T)instance.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(instance)!;
            static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            InTemporaryRoster(root =>
            {
                var store = new CharacterService(Path.Combine(root,"Saves"));
                var (c,goal) = OutdatedGoal();
                store.AddCharacter(c);
                var shell = new MainWindow(store, displayPreferences:new DisplayPreferences(root),profileRoot:root)
                    { ShowInTaskbar=false, ShowActivated=false, Width=950, Height=600 };
                try
                {
                    shell.Show();
                    Click(shell.ResumeCharacter);
                    var sheet = Field<CharacterSheetView>(shell,"_sheet");
                    var tabs = Field<TabControl>(sheet,"tabs");
                    tabs.SelectedIndex=1; shell.UpdateLayout();
                    var fields = Field<TextBox[]>(sheet,"materialFields");
                    var stepper = (StackPanel)fields[0].Parent;
                    var minus = (Button)stepper.Children[0];
                    var plus = (Button)stepper.Children[2];
                    Check(!plus.IsEnabled && minus.IsEnabled && !sheet.HasDraft,"Incorrect full pool state");
                    Click(minus);
                    Check(fields[0].Text=="86" && plus.IsEnabled && sheet.HasDraft && store.LoadCharacters().Single().PowerMaterials==87,
                        "Stepper failed or wrote an unsaved draft");
                    Click(plus);
                    Check(!sheet.HasDraft && !plus.IsEnabled,"Returning to saved values kept draft dirty");
                    tabs.SelectedIndex=3; shell.UpdateLayout();
                    var dock = (DockPanel)((TabItem)tabs.Items[3]).Content;
                    var body = (StackPanel)dock.Children.OfType<ScrollViewer>().Single().Content;
                    var warning = body.Children.OfType<Border>().Select(b => b.Child).OfType<StackPanel>()
                        .SelectMany(p => p.Children.OfType<TextBlock>()).Select(t => t.Text).ToArray();
                    Check(warning.Contains(Loc.T("Sheet.Review")) && warning.Any(t => t.Contains("Power +30")) &&
                        body.Children.OfType<TextBlock>().Any(t => t.Text.Contains("250/250")), "Review or saved budget missing");
                    var actions = (StackPanel)dock.Children.OfType<Border>().Single().Child;
                    var prepare = actions.Children.OfType<Button>().Single(b => Equals(b.Content,Loc.T("Sheet.Prepare")));
                    Check(!shell.HasCalculators && !sheet.HasDraft,"Unexpected existing session");
                    Click(prepare); shell.UpdateLayout();
                    var optimizer = Field<OptimizerView>(shell,"_optimizer");
                    var constraints = Field<OptimizerConstraints>(optimizer,"_constraints");
                    var selected = Field<CheckBox[]>(optimizer,"_priorities").Where(b=>b.IsChecked==true).Select(b=>(string)b.Content);
                    Check(constraints.Request.Profile.CharacterId==c.Id && constraints.Request.Profile.PowerMaterials==87 &&
                        constraints.UnitSlots.SequenceEqual(goal.Constraints.UnitSlots) && selected.Order().SequenceEqual(goal.Priorities.Order()) &&
                        optimizer.HomeResult==null && Field<ToolSession>(shell,"_session").Running==null &&
                        store.LoadCharacters().Single().TargetBuild==c.TargetBuild,"Handoff changed the goal, lost settings or started a search");
                }
                finally { shell.ResetTools(true); shell.Close(); }
            });
        });
    }
}
