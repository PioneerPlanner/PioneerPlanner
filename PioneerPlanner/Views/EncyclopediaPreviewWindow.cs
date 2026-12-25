using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

// Modeless reference viewer. A new request from the main page starts a new
// chain; links inside the preview keep a bounded, independent back history.
internal sealed class EncyclopediaPreviewWindow : Window
{
    private const int HistoryLimit = 12;
    private readonly EncyclopediaCatalog _items;
    private readonly EnemyCatalog _enemies;
    private readonly Grid _body;
    private readonly Button _back;
    private readonly List<PreviewPage> _history = new();
    private PreviewPage? _current;

    private sealed record PreviewPage(UserControl View, string? ItemId,
        DropReference? EnemyReference, int ModeIndex, string Language, double Offset = 0);

    internal EncyclopediaPreviewWindow(EncyclopediaCatalog items, EnemyCatalog enemies)
    {
        _items = items;
        _enemies = enemies;
        Title = Loc.T("Drops.PreviewTitle");
        Width = 560; Height = 720; MinWidth = 390; MinHeight = 340;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.CanResize;
        Background = DropLink.BrushOf("#0B1220");
        FontFamily = new FontFamily("Segoe UI");
        var shell = new DockPanel { LastChildFill = true };
        _back = new Button
        {
            Name = "PreviewBack", Content = BackLabel(), ToolTip = Loc.T("Drops.BackHint"),
            Background = DropLink.BrushOf("#20394A"), Foreground = DropLink.BrushOf("#A7E9F5"),
            FontSize = 13, Height = 32, Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(16, 10, 16, 0), HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed, IsEnabled = false
        };
        _back.Click += (_, _) =>
        {
            try { if (!GoBack()) WarnUnavailable(); }
            catch (Exception ex) { Warn(ex); }
        };
        DockPanel.SetDock(_back, Dock.Top);
        shell.Children.Add(_back);
        _body = new Grid();
        shell.Children.Add(_body);
        Content = shell;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            else if (_back.IsEnabled && Keyboard.Modifiers == ModifierKeys.Alt &&
                     (e.Key == Key.System ? e.SystemKey : e.Key) == Key.Left)
            {
                e.Handled = true;
                if (!e.IsRepeat) _back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
    }

    internal event Action<ItemEncyclopediaView>? ItemViewCreated;
    internal UserControl? CurrentView => _current?.View;
    internal Button BackButton => _back;
    private static string BackLabel() => "← " + Loc.T("Drops.PreviewBack");

    private PreviewPage? CreateItem(string itemId, int modeIndex)
    {
        var view = new ItemEncyclopediaView(_items);
        if (!view.NavigateToItem(itemId)) return null;
        view.UsePreviewLayout();
        ItemViewCreated?.Invoke(view);
        view.EnemyRequested += r => { if (ReferenceEquals(CurrentView, view)) Follow(r, true); };
        view.ItemRequested += id => { if (ReferenceEquals(CurrentView, view)) FollowItem(id); };
        return new(view, itemId, null, modeIndex, Loc.Language);
    }

    private PreviewPage? CreateReference(DropReference reference, bool enemy, int modeIndex)
    {
        if (!enemy) return CreateItem(reference.ItemId, modeIndex);
        var view = new EnemyEncyclopediaView(_enemies, _items);
        view.SetPreviewMode(modeIndex);
        if (!view.NavigateToEnemy(reference)) return null;
        view.UsePreviewLayout();
        view.ItemRequested += r => { if (ReferenceEquals(CurrentView, view)) Follow(r, false); };
        return new(view, null, reference, modeIndex, Loc.Language);
    }

    private PreviewPage? Recreate(PreviewPage page) => page.ItemId is { } id
        ? CreateItem(id, page.ModeIndex)
        : page.EnemyReference is { } reference ? CreateReference(reference, true, page.ModeIndex) : null;

    private static ScrollViewer? DetailScroll(UserControl view) =>
        view.FindName(view is ItemEncyclopediaView ? "Details" : "EnemyDetailsScroll") as ScrollViewer;

    private static PreviewPage Capture(PreviewPage page) =>
        page with { Offset = DetailScroll(page.View)?.VerticalOffset ?? 0 };

    private void Display(PreviewPage page)
    {
        _current = page;
        _body.Children.Clear();
        _body.Children.Add(page.View);
        Title = Loc.T("Drops.PreviewTitle") + " — " + (page.View switch
        {
            ItemEncyclopediaView item => item.PreviewTitle,
            EnemyEncyclopediaView enemy => enemy.PreviewTitle,
            _ => string.Empty
        });
        _back.Content = BackLabel();
        _back.ToolTip = Loc.T("Drops.BackHint");
        _back.IsEnabled = _history.Count != 0;
        _back.Visibility = _back.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        if (page.Offset > 0)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (ReferenceEquals(_current, page)) DetailScroll(page.View)?.ScrollToVerticalOffset(page.Offset);
            }));
        }
    }

    private bool OpenRoot(PreviewPage? page)
    {
        // Invalid links leave both the current view and its history untouched.
        if (page == null) return false;
        _history.Clear();
        Display(page);
        return true;
    }

    internal bool TryPresent(DropReference reference, bool enemy, int modeIndex) =>
        OpenRoot(CreateReference(reference, enemy, modeIndex));

    internal bool TryPresentItem(string itemId, int modeIndex) => OpenRoot(CreateItem(itemId, modeIndex));

    private bool OpenChild(PreviewPage? page)
    {
        if (page == null) return false;
        if (_current is { } current)
        {
            if (current.ItemId == page.ItemId && current.EnemyReference == page.EnemyReference && current.ModeIndex == page.ModeIndex)
                return true;
            _history.Add(Capture(current));
            if (_history.Count > HistoryLimit) _history.RemoveAt(0);
        }
        Display(page);
        return true;
    }

    internal bool GoBack()
    {
        if (_history.Count == 0) return false;
        var previous = _history[^1];
        // Keep the original view (including its drop filters) unless its
        // language is obsolete. In that case rebuild the same exact target.
        if (previous.Language != Loc.Language)
        {
            var translated = Recreate(previous);
            if (translated == null) return false;
            previous = translated with { Offset = previous.Offset };
        }
        _history.RemoveAt(_history.Count - 1);
        Display(previous);
        return true;
    }

    private void WarnUnavailable() => MessageBox.Show(this, Loc.T("Drops.LinkUnavailable"),
        Loc.T("Drops.PreviewTitle"), MessageBoxButton.OK, MessageBoxImage.Information);

    private void Warn(Exception ex) => MessageBox.Show(this, Loc.T("L100") + ex.GetBaseException().Message,
        Loc.T("Drops.PreviewTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);

    private void FollowItem(string itemId)
    {
        try { if (!OpenChild(CreateItem(itemId, _current?.ModeIndex ?? 0))) WarnUnavailable(); }
        catch (Exception ex) { Warn(ex); }
    }

    private void Follow(DropReference reference, bool enemy)
    {
        try { if (!OpenChild(CreateReference(reference, enemy, _current?.ModeIndex ?? 0))) WarnUnavailable(); }
        catch (Exception ex) { Warn(ex); }
    }

    internal void RefreshLanguage()
    {
        if (_current is { } current)
        {
            var translated = Recreate(current);
            if (translated != null) Display(translated with { Offset = Capture(current).Offset });
        }
        _back.Content = BackLabel();
        _back.ToolTip = Loc.T("Drops.BackHint");
    }
}
