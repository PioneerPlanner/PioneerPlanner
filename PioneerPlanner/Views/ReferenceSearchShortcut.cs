using System.Windows.Controls;
using System.Windows.Input;

namespace PioneerPlanner.Views;

internal static class ReferenceSearchShortcut
{
    internal static void Attach(UserControl page, TextBox search)
    {
        page.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F || Keyboard.Modifiers != ModifierKeys.Control ||
                !search.IsVisible || !search.IsEnabled) return;
            search.Focus();
            search.SelectAll();
            e.Handled = true;
        };
    }
}
