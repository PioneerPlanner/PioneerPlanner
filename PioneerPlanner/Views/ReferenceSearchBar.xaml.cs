using System;
using System.Windows;
using System.Windows.Controls;

namespace PioneerPlanner.Views;

public partial class ReferenceSearchBar : UserControl
{
    private Action? _restore;

    public ReferenceSearchBar() => InitializeComponent();

    // A chain of links should lead back to the original search, not an intermediate code.
    internal void Remember(string messageKey, Action restore)
    {
        if (_restore != null) return;
        _restore = restore;
        Notice.SetResourceReference(TextBlock.TextProperty, messageKey);
        Visibility = Visibility.Visible;
    }

    internal void Clear()
    {
        _restore = null;
        Visibility = Visibility.Collapsed;
    }

    private void Keep_Click(object sender, RoutedEventArgs e) => Clear();

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        var restore = _restore;
        Clear();
        restore?.Invoke();
    }
}
