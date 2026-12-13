using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal static class EncyclopediaColumnLayout
{
    private static ColumnDefinition[]? Columns(FrameworkElement view, bool enemy)
    {
        if (view.FindName(enemy ? "ContextColumn" : "CategoryColumn") is not ColumnDefinition first ||
            view.FindName(enemy ? "ListColumn" : "ResultColumn") is not ColumnDefinition middle ||
            view.FindName("DetailColumn") is not ColumnDefinition detail) return null;
        var columns = new[] { first, middle, detail };
        // Preview layout has zero pixel columns. Never read or overwrite that layout.
        return columns.All(c => c.Width.IsStar && c.MinWidth > 0) ? columns : null;
    }

    internal static double[]? Capture(FrameworkElement view, bool enemy)
    {
        var columns = Columns(view, enemy);
        return EncyclopediaLayoutPreferences.Normalize(columns?.Select(c => c.Width.Value).ToArray());
    }

    internal static bool Restore(FrameworkElement view, bool enemy, double[]? weights)
    {
        var columns = Columns(view, enemy);
        var normalized = EncyclopediaLayoutPreferences.Normalize(weights);
        if (columns == null || normalized == null) return false;
        for (int i = 0; i < columns.Length; i++)
            columns[i].Width = new GridLength(normalized[i], GridUnitType.Star);
        return true;
    }
}
