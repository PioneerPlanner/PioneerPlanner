using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

// The current page owns its visual registrations. Updates change brushes and
// checkboxes in place: no navigation, page rebuild or scroll reset on a check.
internal sealed class FarmCollectionMarks
{
    internal const string OwnedBackground = "#232932";
    private readonly FarmCollection _collection;
    private readonly Dictionary<string, List<Action>> _refresh = new(StringComparer.Ordinal);
    internal FarmCollectionMarks(FarmCollection collection)
    {
        _collection = collection;
        collection.Changed += id => { if (_refresh.TryGetValue(id, out var actions)) foreach (var action in actions) action(); };
    }
    internal void Clear() => _refresh.Clear();
    internal void Track(string id, Action refresh)
    {
        if (!_refresh.TryGetValue(id, out var actions)) _refresh.Add(id, actions = new List<Action>());
        actions.Add(refresh); refresh();
    }
    internal Button CreatePriority(string id, string name)
    {
        // A compact text button, without hover popups, only in collection mode.
        var star = new Button
        {
            Width = 22, Height = 20, Padding = new Thickness(0), Margin = new Thickness(0, 0, 2, 0),
            FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = _collection.LoadError == null, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        void Refresh()
        {
            bool priority = _collection.IsPriority(id);
            star.Content = priority ? "★" : "☆";
            star.Foreground = DropLink.BrushOf(priority ? "#EBC886" : "#C2D3E5");
            System.Windows.Automation.AutomationProperties.SetName(star,
                Loc.T(priority ? "Farm.PriorityRemove" : "Farm.PriorityAdd") + " — " + name + " (" + id + ")");
        }
        Track(id, Refresh);
        star.Click += (_, _) =>
        {
            try { _collection.SetPriority(id, !_collection.IsPriority(id)); }
            catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
            {
                Refresh();
                MessageBox.Show(Loc.T("Farm.CollectionWriteError") + "\n" + ex.GetBaseException().Message,
                    Loc.T("Farm.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        return star;
    }
    internal CheckBox Create(string id, string name, Border entry, Brush normalBackground, TextBlock itemLabel, TextBlock rate)
    {
        var check = new CheckBox { VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = _collection.LoadError == null, Margin = new Thickness(0, 0, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetName(check, Loc.T("Farm.Owned") + " — " + name + " (" + id + ")");
        var normal = new[] { itemLabel, rate }.Select(label => (label, label.Foreground, links: label.Inlines.OfType<Hyperlink>().Select(link => (link, link.Foreground)).ToArray())).ToArray();
        var grey = DropLink.BrushOf("#AAB5C1");
        var muted = DropLink.BrushOf(OwnedBackground);
        var badgeText = DropLink.Text("✓ " + Loc.T("Farm.Owned"), "#A7E9F5", bold: true, size: 11);
        badgeText.TextAlignment = TextAlignment.Center;
        var badge = new Border
        {
            Child = badgeText, Background = DropLink.BrushOf("#20394A"),
            BorderBrush = DropLink.BrushOf("#426078"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
        };
        // Replace the rate with the status pill only in collection mode.
        // The unfiltered table and item fiche always retain the original rate.
        var status = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        status.Children.Add(rate); status.Children.Add(badge);
        check.Content = status;
        check.HorizontalAlignment = HorizontalAlignment.Center;
        void Refresh()
        {
            bool owned = _collection.IsOwned(id);
            check.IsChecked = owned;
            entry.Background = owned ? muted : normalBackground;
            rate.Visibility = owned ? Visibility.Collapsed : Visibility.Visible;
            badge.Visibility = owned ? Visibility.Visible : Visibility.Collapsed;
            foreach (var (label, foreground, links) in normal)
            {
                label.Foreground = owned ? grey : foreground;
                foreach (var (link, color) in links) link.Foreground = owned ? grey : color;
            }
        }
        Track(id, Refresh);
        check.Click += (_, _) =>
        {
            try { _collection.SetOwned(id, check.IsChecked == true); }
            catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
            {
                Refresh();
                MessageBox.Show(Loc.T("Farm.CollectionWriteError") + "\n" + ex.GetBaseException().Message,
                    Loc.T("Farm.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        return check;
    }
}
