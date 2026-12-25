using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Documents;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

public partial class EnemyEncyclopediaView : UserControl
{
    internal sealed record ListEntry(EnemyDefinition Definition, string Name, string Zone, bool Rare, bool Boss);
    private readonly EnemyCatalog _catalog;
    private readonly EncyclopediaCatalog? _items;
    private readonly HashSet<string> _navigableItems;
    internal event Action<DropReference>? ItemRequested;
    private DropReference[] _enemyDrops = Array.Empty<DropReference>();
    private DropReference[] _filteredDrops = Array.Empty<DropReference>();
    private bool _refreshingDrops;
    private int _page;
    private (string Id, int Episode, string Difficulty, string Mode)? _dropContext;
    private bool _ready;
    private int Episode => EpisodeFilter.SelectedIndex == 1 ? 2 : 1;
    private string Difficulty => EnemyCatalog.Difficulties[Math.Max(0, DifficultyFilter.SelectedIndex)];
    private string Mode => EnemyCatalog.Modes[Math.Max(0, ModeFilter.SelectedIndex)];

    internal EnemyEncyclopediaView(EnemyCatalog catalog, EncyclopediaCatalog? items = null)
    {
        _catalog = catalog;
        _items = items;
        _navigableItems = items == null ? new HashSet<string>(StringComparer.Ordinal)
            : new EncyclopediaBrowser(items, false).Search(null, ItemSection.All).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        InitializeComponent();
        ReferenceSearchShortcut.Attach(this, SearchBox);
        RefreshLanguage();
    }

    internal EnemyDisplaySettings? CaptureDisplay() => BrowseHeader.Visibility == Visibility.Collapsed ? null :
        new(1, Episode, Difficulty, Mode);

    internal void RestoreDisplay(EnemyDisplaySettings? value)
    {
        if (value?.IsValid != true || BrowseHeader.Visibility == Visibility.Collapsed) return;
        _ready = false;
        try
        {
            EpisodeFilter.SelectedIndex = value.Episode - 1;
            DifficultyFilter.SelectedIndex = Array.IndexOf(EnemyCatalog.Difficulties.ToArray(), value.Difficulty);
            ModeFilter.SelectedIndex = Array.IndexOf(EnemyCatalog.Modes.ToArray(), value.Mode);
        }
        finally { _ready = true; }
        RefreshList();
    }

    internal int CurrentModeIndex => Math.Max(0, ModeFilter.SelectedIndex);
    private void OpenPortrait(object sender, RoutedEventArgs args)
    {
        if (Portrait.Source == null) return;
        var picture = new Image { Source = Portrait.Source, Stretch = Stretch.Uniform, Margin = new Thickness(18) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        var popup = new Window
        {
            Owner = Window.GetWindow(this), Title = DetailTitle.Text,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(650, SystemParameters.WorkArea.Width * .85),
            Height = Math.Min(730, SystemParameters.WorkArea.Height * .85),
            Background = new SolidColorBrush(Color.FromRgb(15, 27, 43)), Content = picture
        };
        popup.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) popup.Close(); };
        popup.ShowDialog();
    }

    internal string PreviewTitle => DetailTitle.Text;

    internal void SetPreviewMode(int index)
    {
        ModeFilter.SelectedIndex = Math.Clamp(index, 0, EnemyCatalog.Modes.Count() - 1);
    }

    internal void UsePreviewLayout()
    {
        BrowseHeader.Visibility = ContextCard.Visibility = ListCard.Visibility = Visibility.Collapsed;
        ContextSplitter.Visibility = ListSplitter.Visibility = Visibility.Collapsed;
        ContextColumn.MinWidth = ListColumn.MinWidth = 0;
        ContextColumn.Width = ContextGap.Width = ListColumn.Width = ListGap.Width = new GridLength(0);
        EnemyDropPanel.IsExpanded = EnemyDropPanel.Visibility == Visibility.Visible;
    }

    internal bool NavigateToEnemy(DropReference reference)
    {
        if (!reference.IsEnemySource || reference.Episode is not (1 or 2) || reference.IsTechnical) return false;
        int difficultyIndex = Array.IndexOf(EnemyCatalog.Difficulties.ToArray(), reference.Difficulty);
        if (difficultyIndex < 0 || !_catalog.Definitions.Any(x => x.Id == reference.SourceId && x.Episodes.Contains(reference.Episode))) return false;
        _dropContext = null; // Explicit navigation starts a fresh drop context.
        _ready = false;
        try
        {
            EpisodeFilter.SelectedIndex = reference.Episode - 1;
            DifficultyFilter.SelectedIndex = difficultyIndex;
            SearchBox.Text = string.Empty;
        }
        finally { _ready = true; }
        RefreshList();
        var target = EnemyList.Items.Cast<ListEntry>().FirstOrDefault(x => x.Definition.Id == reference.SourceId);
        if (target == null) return false;
        EnemyList.SelectedItem = target;
        if (EnemyList.IsLoaded && EnemyList.IsVisible) EnemyList.ScrollIntoView(target);
        else Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
        {
            if (EnemyList.IsVisible && ReferenceEquals(EnemyList.SelectedItem, target)) EnemyList.ScrollIntoView(target);
        }));
        if (_enemyDrops.Contains(reference)) EnemyDropSection.SelectedItem = reference.SectionId;
        EnemyDetailsScroll.ScrollToTop();
        return true;
    }

    public void FocusSearch() => SearchBox.Focus();
    public void RefreshLanguage()
    {
        _ready = false;
        int ep = Math.Max(0, EpisodeFilter.SelectedIndex), difficulty = Math.Max(0, DifficultyFilter.SelectedIndex), mode = Math.Max(0, ModeFilter.SelectedIndex);
        EpisodeFilter.ItemsSource = new[] { Loc.T("Drops.Episode") + " I", Loc.T("Drops.Episode") + " II" };
        DifficultyFilter.ItemsSource = EnemyCatalog.Difficulties.Select(d => Loc.T("Drops.Difficulty." + d)).ToArray();
        ModeFilter.ItemsSource = EnemyCatalog.Modes.Select(m => Loc.T("Enemies." + m)).ToArray();
        EpisodeFilter.SelectedIndex = ep; DifficultyFilter.SelectedIndex = difficulty; ModeFilter.SelectedIndex = mode;
        _ready = true;
        RefreshList();
    }
    private void Filter_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) RefreshList(); }
    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e) { if (_ready) RefreshList(); }
    private void Enemy_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) ShowDetail(); }

    private void RefreshList()
    {
        var previousId = (EnemyList.SelectedItem as ListEntry)?.Definition.Id;
        var rows = _catalog.Browse(Episode, Difficulty, SearchBox.Text).Select(x => new ListEntry(x, x.DisplayName(Difficulty), Loc.T("Enemies.Zone." + _catalog.ZoneFor(x, Episode)), x.Rare, x.Boss)).ToArray();
        _ready = false;
        var view = new ListCollectionView(rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ListEntry.Zone)));
        EnemyList.ItemsSource = view;
        EnemyList.SelectedItem = rows.FirstOrDefault(x => x.Definition.Id == previousId) ?? rows.FirstOrDefault();
        CountLabel.Text = Loc.F("Enemies.Count", rows.Length);
        _ready = true;
        ShowDetail();
    }

    private void ShowDetail()
    {
        PrimaryStatsGrid.Children.Clear(); StatsGrid.Children.Clear(); ResistGrid.Children.Clear(); WeaknessRows.Children.Clear(); WeaknessNote.Text = string.Empty;
        var enemy = (EnemyList.SelectedItem as ListEntry)?.Definition;
        string? portraitId = null;
        if (enemy != null && enemy.Id.Length is > 0 and <= 80 &&
            enemy.Id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            bool variant = Difficulty == "Ultimate" && enemy.UltimateName != enemy.Name;
            portraitId = enemy.Id + (variant ? "_U" : "");
        }
        MagVisuals.ShowArt(Portrait, "Enemies", portraitId, 140);
        PortraitButton.Visibility = Portrait.Visibility;
        PortraitButton.ToolTip = (Loc.Language == "fr" ? "Agrandir · " : "Enlarge · ") + enemy?.DisplayName(Difficulty);
        System.Windows.Automation.AutomationProperties.SetName(PortraitButton, (string)PortraitButton.ToolTip);
        DetailBody.Visibility = enemy == null ? Visibility.Collapsed : Visibility.Visible;
        if (enemy == null) { _dropContext = null; DetailTitle.Text = Loc.T("Enemies.Empty"); DetailSubtitle.Text = ""; return; }
        DetailTitle.Text = enemy.DisplayName(Difficulty);
        DetailSubtitle.Text = Loc.T("Drops.Episode") + (Episode == 1 ? " I" : " II") + " · " + Loc.T("Drops.Difficulty." + Difficulty) + " · " + Loc.T("Enemies." + Mode)
            + " · " + Loc.T("Enemies.Zone." + _catalog.ZoneFor(enemy, Episode))
            + (enemy.Rare ? " · " + Loc.T("Enemies.Rare") : "") + (enemy.Boss ? " · " + Loc.T("Enemies.Boss") : "");
        foreach (var key in EnemyCatalog.StatKeys)
        {
            bool primary = key is "HP" or "EXP";
            AddTile(primary ? PrimaryStatsGrid : StatsGrid, key, _catalog.Value(enemy, Episode, Mode, Difficulty, key),
                key switch { "HP" => "#8DDEA5", "EXP" => "#EBC886", _ => "#D9E7F5" }, primary);
        }
        ShowWeakness(enemy);
        foreach (var key in EnemyCatalog.ResistKeys) AddResistanceRow(key, _catalog.Value(enemy, Episode, Mode, Difficulty, key, true));
        RefreshDrops(enemy);
    }

    private void RefreshDrops(EnemyDefinition enemy)
    {
        var context = (enemy.Id, Episode, Difficulty, Mode);
        bool preserve = _dropContext == context;
        string? section = preserve && EnemyDropSection.SelectedIndex > 0 ? EnemyDropSection.SelectedItem as string : null;
        bool expanded = preserve && EnemyDropPanel.IsExpanded;
        _dropContext = context;
        EnemyDropPanel.IsExpanded = expanded;
        _enemyDrops = _items?.Drops.ForEnemy(enemy.Id, Episode, Difficulty).ToArray() ?? Array.Empty<DropReference>();
        EnemyDropSummary.Text = _items?.Drops.Available != true ? Loc.T("Drops.Unavailable")
            : _enemyDrops.Length == 0 ? Loc.T("Enemies.Drops.None") : Loc.F("Drops.Count", _enemyDrops.Length);
        int unconfirmed = _enemyDrops.Count(r => r.IsAcquisitionUnconfirmed);
        EnemyDropAcquisitionWarning.Text = unconfirmed > 0 ? Loc.F("Drops.UnconfirmedSummary", unconfirmed) : "";
        EnemyDropAcquisitionWarning.Visibility = unconfirmed > 0 ? Visibility.Visible : Visibility.Collapsed;
        EnemyDropPanel.Visibility = _enemyDrops.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _refreshingDrops = true;
        try
        {
            EnemyDropSection.ItemsSource = _enemyDrops.Select(x => x.SectionId).Distinct()
                .OrderBy(DropPresentation.SectionOrder).Prepend(Loc.T("Drops.Any")).ToArray();
            EnemyDropSection.SelectedIndex = 0;
            if (section != null && EnemyDropSection.Items.Contains(section)) EnemyDropSection.SelectedItem = section;
        }
        finally { _refreshingDrops = false; }
        ApplyDropFilter(resetPage: !preserve);
    }

    private void EnemyDropSection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready && !_refreshingDrops) ApplyDropFilter();
    }
    private void ApplyDropFilter(bool resetPage = true)
    {
        string? section = EnemyDropSection.SelectedIndex > 0 ? EnemyDropSection.SelectedItem as string : null;
        _filteredDrops = _enemyDrops.Where(x => section == null || x.SectionId == section)
            .OrderBy(x => DropPresentation.SectionOrder(x.SectionId))
            .ThenBy(x => _items?.Find(x.ItemId)?.Name(Loc.Language == "fr") ?? x.ItemId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.ItemId, StringComparer.Ordinal).ThenBy(x => x.Fraction, StringComparer.Ordinal).ToArray();
        if (resetPage) _page = 0;
        RenderDrops();
    }
    private void RenderDrops()
    {
        int pages = DropPresentation.PageCount(_filteredDrops.Length);
        _page = Math.Clamp(_page, 0, pages - 1);
        EnemyDropRows.Children.Clear();
        foreach (var drop in _filteredDrops.Skip(_page * DropPresentation.PageSize).Take(DropPresentation.PageSize))
        {
            var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(29) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var badge = new SectionIdIcon { SectionId = drop.SectionId, Width = 17, Height = 17,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            badge.ToolTip = drop.SectionId;
            row.Children.Add(badge);
            var label = _items?.Find(drop.ItemId)?.Name(Loc.Language == "fr") ?? drop.ItemId;
            var name = new TextBlock { Foreground = Brush("#D9E7F5"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 7, 0) };
            if (_navigableItems.Contains(drop.ItemId))
            {
                var link = new Hyperlink(new Run(label)) { Foreground = Brush("#75D7E8"), ToolTip = Loc.T("Drops.OpenItem") + " — " + drop.ItemId };
                link.Click += (_, _) => ItemRequested?.Invoke(drop);
                name.Inlines.Add(link);
            }
            else { name.Text = label; name.ToolTip = Loc.T("Drops.LinkUnavailable") + " — " + drop.ItemId; }
            Grid.SetColumn(name, 1); row.Children.Add(name);
            var rate = new TextBlock { Text = drop.DisplayRate, Foreground = Brush("#EBC886"), ToolTip = drop.DisplayRateNote,
                VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(rate, 2); row.Children.Add(rate);
            if (drop.IsAcquisitionUnconfirmed)
            {
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var warning = new TextBlock { Text = drop.AcquisitionWarning, Foreground = Brush("#EBC886"),
                    FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 3) };
                Grid.SetRow(warning, 1); Grid.SetColumnSpan(warning, 3); row.Children.Add(warning);
            }
            EnemyDropRows.Children.Add(new Border { BorderBrush = Brush("#294256"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 3, 0, 3), Child = row });
        }
        EnemyDropCount.Text = Loc.F("Drops.FilteredCount", _filteredDrops.Length, _enemyDrops.Length);
        EnemyDropPager.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
        EnemyDropPrevious.IsEnabled = _page > 0;
        EnemyDropNext.IsEnabled = _page + 1 < pages;
        EnemyDropPage.Text = Loc.F("Drops.Page", _page + 1, pages);
    }
    private void EnemyDropPrevious_Click(object sender, RoutedEventArgs e) { _page--; RenderDrops(); }
    private void EnemyDropNext_Click(object sender, RoutedEventArgs e) { _page++; RenderDrops(); }

    private static string ElementColor(string key) => key switch
    {
        "EFR" => "#EE8585", "EIC" => "#80BAF4", "ETH" => "#E7D176", "EDK" => "#AE92DF", _ => "#EEEEEE"
    };
    private static string ElementName(string key) => Loc.T("Enemies.Element." + key);

    // Small vector symbols keep their appearance on systems without emoji fonts.
    private static FrameworkElement ElementIcon(string key, double size)
    {
        string path = key switch
        {
            "EFR" => "M12,2 C14,8 20,10 20,15 C20,20 16,22 12,22 C7,22 4,18 4,14 C4,10 8,8 9,5 C9,9 11,10 12,12 C15,9 12,6 12,2 Z",
            "EIC" => "M12,2 L12,22 M3.34,7 L20.66,17 M3.34,17 L20.66,7 M8,4 L12,8 L16,4 M8,20 L12,16 L16,20 M3,11 L8,10 L7,5 M17,19 L16,14 L21,13 M3,13 L8,14 L7,19 M17,5 L16,10 L21,11",
            "ETH" => "M13,2 L4,14 L11,14 L10,22 L20,9 L13,9 Z",
            "EDK" => "M18,3 A9,9 0 1 0 21,17 A8,8 0 0 1 18,3 Z",
            _ => "M12,6 A6,6 0 1 0 12,18 A6,6 0 1 0 12,6 M12,1 L12,4 M12,20 L12,23 M1,12 L4,12 M20,12 L23,12 M4,4 L6,6 M18,18 L20,20 M4,20 L6,18 M18,6 L20,4"
        };
        return new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(path), Width = size, Height = size, Stretch = Stretch.Uniform,
            Stroke = Brush(ElementColor(key)), StrokeThickness = 1.7, StrokeLineJoin = PenLineJoin.Round,
            Fill = key is "EFR" or "ETH" or "EDK" ? Brush(ElementColor(key)) : Brushes.Transparent,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), ToolTip = ElementName(key)
        };
    }

    private void ShowWeakness(EnemyDefinition enemy)
    {
        var keys = _catalog.WeakestElements(enemy, Episode, Mode, Difficulty);
        if (keys == null)
        {
            WeaknessNote.Text = Loc.T("Enemies.Weakness.Unknown");
            return;
        }
        int minimum = _catalog.Value(enemy, Episode, Mode, Difficulty, keys[0], true)!.Value;
        // Do not call a high minimum a vulnerability. Preserve the exact raw resistance.
        if (minimum >= 100)
        {
            WeaknessNote.Text = Loc.F("Enemies.Weakness.High", minimum);
            return;
        }
        foreach (var key in keys)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            row.Children.Add(ElementIcon(key, 24));
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = key + " · " + minimum, ToolTip = ElementName(key), Foreground = Brush(ElementColor(key)),
                FontSize = 15, FontWeight = FontWeights.SemiBold });
            text.Children.Add(new TextBlock { Text = key switch { "EFR" => "Foie · Gifoie · Rafoie", "EIC" => "Barta · Gibarta · Rabarta", _ => "Zonde · Gizonde · Razonde" },
                Foreground = Brush("#D9E7F5"), FontSize = 12 });
            row.Children.Add(text);
            WeaknessRows.Children.Add(row);
        }
        WeaknessNote.Text = Loc.T(keys.Count == 3 ? "Enemies.Weakness.Equal" : "Enemies.Weakness.Note");
    }

    private void AddResistanceRow(string key, int? value)
    {
        var row = new Grid { Margin = new Thickness(0, 2, 0, 5), ToolTip = key + " · " + ElementName(key) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(39) });
        row.Children.Add(ElementIcon(key, 15));
        var name = new TextBlock { Text = key, ToolTip = ElementName(key), Foreground = Brush(ElementColor(key)), VerticalAlignment = VerticalAlignment.Center, FontSize = 12, FontWeight = FontWeights.SemiBold };
        Grid.SetColumn(name, 1); row.Children.Add(name);
        var bar = new Grid { Height = 7, VerticalAlignment = VerticalAlignment.Center, Background = Brush("#293D50"), ClipToBounds = true };
        double fraction = value.HasValue ? Math.Clamp(value.Value, 0, 100) / 100d : 0;
        // Use proportional columns instead of relying on ActualWidth during initial layout.
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(fraction, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - fraction, GridUnitType.Star) });
        if (value.HasValue && fraction > 0) bar.Children.Add(new Border { Background = Brush(ElementColor(key)), CornerRadius = new CornerRadius(2) });
        Grid.SetColumn(bar, 2); row.Children.Add(bar);
        var number = new TextBlock { Text = value?.ToString() ?? "—", Foreground = Brush(ElementColor(key)), TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(number, 3); row.Children.Add(number);
        ResistGrid.Children.Add(row);
    }

    private static void AddTile(Panel target, string label, int? value, string color, bool primary)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brush("#9CB5CB"), FontSize = 12 });
        stack.Children.Add(new TextBlock { Text = value?.ToString() ?? "—", Foreground = Brush(color), FontSize = primary ? 23 : 16, FontWeight = FontWeights.SemiBold });
        target.Children.Add(new Border { Background = Brush("#1D3043"), CornerRadius = new CornerRadius(5), Margin = new Thickness(0,0,5,5), Padding = primary ? new Thickness(9,8,9,8) : new Thickness(6,5,6,5), Child = stack });
    }
    private static Brush Brush(string value) => (Brush)new BrushConverter().ConvertFromString(value)!;
}
