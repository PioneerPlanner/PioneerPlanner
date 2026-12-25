using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void EncyclopediaScrollTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        Run("Encyclopedia: obsolete scroll indices and rapid list shrink on a loaded WPF view", () =>
        {
            Exception? failure = null;
            Action exercise = () =>
            {
                Window? host = null;
                try
                {
                    var view = new ItemEncyclopediaView(catalog);
                    var list = (ListBox)view.FindName("Results");
                    var categories = (ListBox)view.FindName("CategoryList");
                    var query = (TextBox)view.FindName("Query");
                    host = new Window { Content = view, Width = 1050, Height = 650,
                        ShowInTaskbar = false, ShowActivated = false };
                    host.Show();
                    void Pump()
                    {
                        host.UpdateLayout();
                        Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), DispatcherPriority.ApplicationIdle);
                        host.UpdateLayout();
                    }
                    void Go(ItemSection section) => categories.SelectedItem = categories.Items.Cast<ItemCategory>()
                        .Single(c => c.Section == section && !c.IsFamily);
                    static T? FindVisual<T>(DependencyObject root) where T : DependencyObject
                    {
                        if (root is T result) return result;
                        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                            if (FindVisual<T>(VisualTreeHelper.GetChild(root, i)) is T found) return found;
                        return null;
                    }
                    Pump();
                    Check(list.Items.Count == 793 && view.IsLoaded, "Loaded catalogue");
                    Check(VirtualizingPanel.GetIsVirtualizing(list) &&
                        VirtualizingPanel.GetScrollUnit(list) == ScrollUnit.Item, "Virtualized item scrolling");
                    list.SelectedIndex = 429;
                    list.ScrollIntoView(list.SelectedItem);
                    Pump();
                    Go(ItemSection.Armor);
                    Pump();
                    Check(list.Items.Count == 53 && list.SelectedIndex >= 0 && list.SelectedIndex < 53, "Shrink to armor");
                    var panel = FindVisual<EncyclopediaVirtualizingPanel>(list);
                    Check(panel != null, "Guarded panel is not installed");
                    // Simulate an obsolete WPF request after a large-to-small source replacement.
                    panel!.BringIndexIntoViewPublic(429);
                    panel.BringIndexIntoViewPublic(-1);
                    Pump();
                    for (int i = 0; i < 4; i++)
                    {
                        Go(ItemSection.All);
                        list.SelectedIndex = 429;
                        list.ScrollIntoView(list.SelectedItem);
                        Go(ItemSection.Armor);
                        Go(ItemSection.Unit);
                        Check(list.Items.Count == (i == 0 ? 72 : 3), "Shrink to Units with remembered filter");
                        categories.SelectedItem = categories.Items.Cast<ItemCategory>().Single(c => c.UnitFamily == "Battle");
                        Pump();
                        Check(list.Items.Count == 3 && list.SelectedIndex >= 0 && list.SelectedIndex < 3, "Shrink to Battle Units");
                        Go(ItemSection.Shield);
                        query.Text = "010229";
                        query.Text = "no-match-for-scroll-regression";
                        Pump();
                        Check(list.Items.Count == 0 && list.SelectedIndex == -1, "Empty selection after shrink");
                        query.Clear();
                        Go(ItemSection.All);
                        Pump();
                        Check(list.Items.Count == 793 && list.SelectedIndex >= 0 && list.SelectedIndex < 793, "Recovery after rapid changes");
                    }
                }
                catch (Exception ex) { failure = ex; }
                finally { host?.Close(); }
            };
            exercise();
            if (failure != null) throw new InvalidOperationException("Encyclopedia scrolling check failed", failure);
        });
    }
}
