using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PioneerPlanner.Views;

// Keep a finite viewport for the tools' own scroll viewers. Below their design
// width, shrink just enough to keep both columns usable. Never enlarge text.
internal sealed class ToolSurface : Decorator
{
    private readonly double width;
    private readonly double height;
    private readonly ScaleTransform scale = new();

    internal ToolSurface(FrameworkElement view, double width, double height)
    {
        this.width = width;
        this.height = height;
        if (view is UserControl tool)
        {
            tool.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            tool.VerticalContentAlignment = VerticalAlignment.Stretch;
        }
        Child = view;
        view.RenderTransform = scale;
        Visibility = Visibility.Collapsed;
        ClipToBounds = true;
        // The shell's implicit button style is sized for navigation only.
        if (Application.Current?.TryFindResource(typeof(Button)) is Style buttons)
            Resources[typeof(Button)] = buttons;
    }

    internal static double Factor(Size size, double width, double height) =>
        Math.Clamp(Math.Min(size.Width / width, size.Height / height), 0.1, 1);

    protected override Size MeasureOverride(Size available)
    {
        double f = Factor(available, width, height);
        Child.Measure(new Size(available.Width / f, available.Height / f));
        return new Size(Math.Min(available.Width, Child.DesiredSize.Width * f),
                        Math.Min(available.Height, Child.DesiredSize.Height * f));
    }

    protected override Size ArrangeOverride(Size size)
    {
        double f = Factor(size, width, height);
        scale.ScaleX = scale.ScaleY = f;
        Child.Arrange(new Rect(0, 0, size.Width / f, size.Height / f));
        return size;
    }
}
