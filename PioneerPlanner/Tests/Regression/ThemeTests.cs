using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PioneerPlanner.Views;

internal static partial class Program
{
    private static void ThemeTests()
    {
        Run("Theme: WPF button content, checkbox, slider, progress and disclosure templates", () =>
        {
            static void Layout(Control control)
            {
                control.ApplyTemplate();
                control.Measure(new Size(260,50));
                control.Arrange(new Rect(0,0,260,50));
                control.UpdateLayout();
            }
            var resources = Application.Current.Resources;
            var button = new Button { Content = "Go", Style = (Style)resources["PioneerPrimary"] };
            ActionIcon.SetData(button, (System.Windows.Media.Geometry)resources["IconRun"]);
            Layout(button);
            var icon = (System.Windows.Shapes.Path)button.Template.FindName("Icon", button);
            Check(icon.Data != null && icon.Visibility == Visibility.Visible && Equals(button.Content,"Go"), "Missing action label or icon");
            ActionIcon.SetData(button, null);
            Layout(button);
            Check(icon.Visibility == Visibility.Collapsed, "Empty icon still occupies space");
            var check = new CheckBox { Style = (Style)resources[typeof(CheckBox)], IsChecked = true };
            Layout(check);
            var tick = (FrameworkElement)check.Template.FindName("Tick", check);
            Check(tick.Visibility == Visibility.Visible, "Checked mark hidden");
            check.IsChecked = false;
            Check(tick.Visibility != Visibility.Visible, "Unchecked mark shown");
            var slider = new Slider { Style = (Style)resources[typeof(Slider)], Minimum = 1, Maximum = 200, Value = 130 };
            Layout(slider);
            var track = (Track)slider.Template.FindName("PART_Track", slider);
            Check(track.Thumb != null && track.Value == 130 && track.Maximum == 200, "Slider track detached");
            slider.Value = 42;
            Layout(slider);
            Check(track.Value == 42, "Track value not updated");
            var bar = new ProgressBar { Style = (Style)resources[typeof(ProgressBar)], Maximum=200, Value=0 };
            Layout(bar);
            bar.Value = 100;
            Layout(bar);
            var fill = (FrameworkElement)bar.Template.FindName("PART_Indicator", bar);
            Check(bar.Template.FindName("PART_Track", bar) is FrameworkElement && Math.Abs(fill.Width - 130) < 1, "Progress ratio lost");
            var expander = new Expander { Style = (Style)resources[typeof(Expander)], Header="Header", Content="Details" };
            Layout(expander);
            var body = (ContentPresenter)expander.Template.FindName("ExpandSite", expander);
            Check(body.Visibility == Visibility.Collapsed, "Details expanded by default");
            expander.IsExpanded = true;
            Layout(expander);
            Check(body.Visibility == Visibility.Visible && Equals(body.Content,"Details"), "Details missing");
        });
    }
}
