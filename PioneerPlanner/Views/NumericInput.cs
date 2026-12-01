using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Linq;
namespace PioneerPlanner.Views;
internal static class NumericInput
{
    public static void Attach(TextBox box)
    {
        box.GotKeyboardFocus += (_, _) => box.SelectAll();
        box.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (!box.IsKeyboardFocusWithin) { e.Handled = true; box.Focus(); box.SelectAll(); }
        };
        box.PreviewTextInput += (_, e) => e.Handled = !Digits(e.Text);
        DataObject.AddPastingHandler(box, (_, e) =>
        {
            if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText) ||
                e.DataObject.GetData(DataFormats.UnicodeText) is not string value || !Digits(value)) e.CancelCommand();
        });
        box.AllowDrop = false;
        box.PreviewKeyDown += (_, e) => { if (e.Key == Key.Space) e.Handled = true; };
    }
    static bool Digits(string value) => value.Length > 0 && value.All(c => c >= '0' && c <= '9');
}
