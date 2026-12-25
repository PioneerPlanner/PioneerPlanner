using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PioneerPlanner.Views;

// Keep button text available to automation, access keys and localization.
public static class ActionIcon
{
    public static readonly DependencyProperty DataProperty =
        DependencyProperty.RegisterAttached("Data", typeof(Geometry), typeof(ActionIcon), new PropertyMetadata(null));

    public static Geometry? GetData(DependencyObject target) => (Geometry?)target.GetValue(DataProperty);
    public static void SetData(DependencyObject target, Geometry? value) => target.SetValue(DataProperty, value);

    internal static void Apply(Button button, string key, string? style = null)
    {
        button.SetResourceReference(DataProperty, key);
        if (style != null) button.SetResourceReference(FrameworkElement.StyleProperty, style);
    }
}
