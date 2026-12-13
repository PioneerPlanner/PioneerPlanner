using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace PioneerPlanner.Views;

// One local style for the two main tool tab strips. The MAG workspace keeps
// its retained pages outside the TabControl; character tabs use SelectedContent.
internal static class IntegratedTabs
{
    private static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

    internal static void Apply(TabControl tabs, bool headersOnly = false)
    {
        tabs.OverridesDefaultStyle = true;
        tabs.HorizontalAlignment = HorizontalAlignment.Stretch;
        tabs.TabStripPlacement = Dock.Top;
        tabs.ItemContainerStyle = HeaderStyle();

        var layout = new FrameworkElementFactory(typeof(DockPanel));
        layout.SetValue(DockPanel.LastChildFillProperty, true);

        // WrapPanel measures each complete header, including its rounded border.
        // Unlike the standard TabPanel it does not redistribute header widths.
        var headers = new FrameworkElementFactory(typeof(WrapPanel));
        headers.SetValue(Panel.IsItemsHostProperty, true);
        headers.SetValue(WrapPanel.OrientationProperty, Orientation.Horizontal);
        headers.SetValue(KeyboardNavigation.TabNavigationProperty, KeyboardNavigationMode.Once);
        headers.SetValue(KeyboardNavigation.DirectionalNavigationProperty, KeyboardNavigationMode.Contained);
        if (headersOnly)
        {
            var rule = new FrameworkElementFactory(typeof(Border));
            rule.SetValue(DockPanel.DockProperty, Dock.Bottom);
            rule.SetValue(FrameworkElement.HeightProperty, 1d);
            rule.SetValue(Border.BackgroundProperty, B("#304B63"));
            layout.AppendChild(rule);
            layout.AppendChild(headers);
        }
        else
        {
            headers.SetValue(DockPanel.DockProperty, Dock.Top);
            layout.AppendChild(headers);
            var panel = new FrameworkElementFactory(typeof(Border));
            panel.SetValue(Border.CornerRadiusProperty, new CornerRadius(0, 9, 9, 9));
            panel.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            panel.SetBinding(Border.BackgroundProperty, FromParent("Background"));
            panel.SetBinding(Border.BorderBrushProperty, FromParent("BorderBrush"));
            panel.SetBinding(Border.PaddingProperty, FromParent("Padding"));
            var content = new FrameworkElementFactory(typeof(ContentPresenter), "PART_SelectedContentHost");
            content.SetValue(ContentPresenter.ContentSourceProperty, "SelectedContent");
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
            panel.AppendChild(content);
            layout.AppendChild(panel);
        }
        tabs.Template = new ControlTemplate(typeof(TabControl)) { VisualTree = layout };
    }

    private static Binding FromParent(string name) => new(name) { RelativeSource = RelativeSource.TemplatedParent };

    private static Style HeaderStyle()
    {
        var style = new Style(typeof(TabItem));
        // Avoid platform theme triggers that may change the selected tab's margins.
        style.Setters.Add(new Setter(FrameworkElement.OverridesDefaultStyleProperty, true));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 14d));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        style.Setters.Add(new Setter(Control.ForegroundProperty, B("#D9E7F5")));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0)));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 36d));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(16, 8, 16, 8)));

        var shell = new FrameworkElementFactory(typeof(Border), "TabShell");
        shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        shell.SetValue(Border.BackgroundProperty, B("#182638"));
        shell.SetValue(Border.BorderBrushProperty, B("#304B63"));
        shell.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        shell.SetBinding(Border.PaddingProperty, FromParent("Padding"));
        var header = new FrameworkElementFactory(typeof(ContentPresenter));
        header.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        header.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        header.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        header.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        header.SetBinding(TextElement.ForegroundProperty, FromParent("Foreground"));
        shell.AppendChild(header);
        var template = new ControlTemplate(typeof(TabItem)) { VisualTree = shell };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, B("#20394A"), "TabShell"));
        template.Triggers.Add(hover);
        var selected = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, B("#214858"), "TabShell"));
        selected.Setters.Add(new Setter(Border.CornerRadiusProperty, new CornerRadius(8, 8, 0, 0), "TabShell"));
        selected.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 0), "TabShell"));
        selected.Setters.Add(new Setter(Border.BorderBrushProperty, B("#63D8F0"), "TabShell"));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, B("#A5EDF5")));
        template.Triggers.Add(selected);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, B("#E1ECF7"), "TabShell"));
        template.Triggers.Add(focus);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45d, "TabShell"));
        template.Triggers.Add(disabled);
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }
}
