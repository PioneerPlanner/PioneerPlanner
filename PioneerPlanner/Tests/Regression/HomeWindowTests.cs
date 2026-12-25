using System.IO;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void HomeWindowTests()
    {
        Run("Home: WPF resume, goal shortcuts, synchronized navigation, restore and live marks", () =>
        {
            InTemporaryRoster(root =>
            {
                var saves = new CharacterService(Path.Combine(root,"Saves"));
                var display = new DisplayPreferences(root);
                var shell = new MainWindow(saves, displayPreferences:display, profileRoot:root)
                    { ShowInTaskbar=false, ShowActivated=false, Width=950, Height=600 };
                void Click(string name)
                {
                    ((Button)shell.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    shell.UpdateLayout();
                }
                try
                {
                    shell.Show();
                    Click("HomeNav");
                    Check(shell.RosterHint.IsVisible && !shell.CharacterOverview.IsVisible &&
                        shell.ResumeCharacter.IsEnabled && shell.DropsHost.Content == null, "First-run view built a matrix or lost create");
                    var a = new Character { Name="First", CreatedAt=new DateTime(2020,1,1), Level=70 };
                    var b = new Character { Name="Second", CreatedAt=new DateTime(2021,1,1), Level=80 };
                    saves.AddCharacter(a); saves.AddCharacter(b);
                    shell.RefreshCharacters();
                    Check(shell.HomeName.Text == b.Name, "Expected newest fallback");
                    Click("ResumeCharacter");
                    Check(shell.SheetNav.IsVisible && display.LoadLastSheet()==b.Id, "Resume did not open the correct sheet");
                    Click("HomeNav"); Click("ResumeCharacter");
                    Check(shell.ToolsHost.Children.Count==1, "Resume duplicated the sheet");
                    var marks = new FarmCollection(root);
                    marks.SetPriority("005100",true);
                    shell.ResetTools(true);
                    Click("HomeNav");
                    Check(shell.HomeGoalList.Items.Count==1 && shell.HomeProgress.Value==0, "Restored marks missing");
                    var item=(ContentPresenter)shell.HomeGoalList.ItemContainerGenerator.ContainerFromIndex(0);
                    item.ApplyTemplate();
                    var row = (Button)System.Windows.Media.VisualTreeHelper.GetChild(item,0);
                    Check(Equals(row.Tag,"005100"), "Objective shortcut lost its identifier");
                    row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); shell.UpdateLayout();
                    var view = shell.DropsHost.Content as DropTableWorkspace
                        ?? throw new InvalidOperationException("Farm view did not open");
                    var tabs=(TabControl)view.Content;
                    var collection=(DropMatrixView)((TabItem)tabs.Items[1]).Content;
                    var goals=((Grid)collection.Content).Children.OfType<FarmObjectivesView>().Single();
                    Check(view.CurrentPage==FarmPage.Goals && Equals(shell.GoalsNav.Tag,"Current") &&
                        goals.SelectedId=="005100", "Objective link not selected");
                    var zone = (ComboBox)typeof(DropMatrixView).GetField("_zone",
                        System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(collection)!;
                    Click("CollectionNav");
                    zone.SelectedIndex=1;
                    Check(view.CurrentPage==FarmPage.Collection && Equals(shell.CollectionNav.Tag,"Current"), "Collection shortcut");
                    Click("GoalsNav");
                    collection.ShowObjectives(false);
                    Check(Equals(shell.CollectionNav.Tag,"Current") && shell.GoalsNav.Tag==null, "Back link out of sync");
                    Check(zone.SelectedIndex==1, "Goals reset the selected collection zone");
                    tabs.SelectedIndex=0;
                    Check(Equals(shell.DropsNav.Tag,"Current") && shell.CollectionNav.Tag==null, "Matrix tab out of sync");
                    Click("GoalsNav"); Click("DropsNav");
                    Check(view.CurrentPage==FarmPage.Table && ReferenceEquals(view,shell.DropsHost.Content), "Farm shortcut rebuilt the workspace");
                    Click("HomeNav");
                    var shared=(FarmCollection)typeof(MainWindow).GetField("_farmCollection",
                        System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(shell)!;
                    shared.SetOwned("005100",true);
                    Check(shell.HomeGoalList.Items.Count==0 && shell.HomeProgress.Value>0 &&
                        shell.HomeGoalsHint.Visibility==Visibility.Visible, "Home did not reflect live collection change");
                    Click("HomePlanner");
                    var mags = shell.ToolsHost.Children.OfType<ToolSurface>().Select(host => host.Child).OfType<MagWorkspace>().Single();
                    var nav=(TabControl)typeof(MagWorkspace).GetField("navigation",
                        System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(mags)!;
                    Check(nav.SelectedIndex==2 && Equals(shell.MagsNav.Tag,"Current"), "Planner shortcut");
                }
                finally { shell.ResetTools(true); shell.Close(); }
            });
        });
    }
}
