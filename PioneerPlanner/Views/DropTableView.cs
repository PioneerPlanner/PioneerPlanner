using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

// Bounded page of rows, independent of the encyclopedia selections and filters.
internal sealed class DropTableView : UserControl
{
    internal event Action<DropReference>? EnemyRequested;
    internal event Action<DropReference>? ItemRequested;
    private sealed record Choice(string? Key, string Label);
    private readonly DropTableCatalog _catalog;
    private readonly ComboBox _episode = new(), _difficulty = new(), _zone = new(), _section = new();
    private readonly TextBox _search = new() { Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title = Text("", "#E1ECF7", 28, true), _note = Text("", "#EBC886", 12),
        _zoneNote = Text("", "#9CB5CB", 11), _count = Text("", "#63D8F0", 13, true), _pageLabel = Text("", "#ACC2D6", 12);
    private readonly TextBlock _episodeLabel = Text("", "#9CB5CB", 12), _difficultyLabel = Text("", "#9CB5CB", 12),
        _zoneLabel = Text("", "#9CB5CB", 12), _sectionLabel = Text("", "#9CB5CB", 12), _searchLabel = Text("", "#9CB5CB", 12);
    private readonly Button _previous = ActionButton(), _next = ActionButton(), _reset = ActionButton();
    private readonly StackPanel _rows = new();
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Visible, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly Grid _header = new();
    private bool _ready;
    private int _page;
    private DropTableRow[] _filtered = Array.Empty<DropTableRow>();

    internal DropTableView(DropTableCatalog catalog)
    {
        _catalog = catalog;
        _search.SetResourceReference(FrameworkElement.StyleProperty, "PioneerSearchField");
        var layout = new Grid { Margin = new Thickness(18, 14, 14, 14) };
        foreach (var size in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
            layout.RowDefinitions.Add(new RowDefinition { Height = size });
        var top = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        top.Children.Add(_title);
        _note.Margin = new Thickness(0, 4, 0, 3);
        top.Children.Add(_note); top.Children.Add(_zoneNote);
        var filters = new WrapPanel { Margin = new Thickness(0, 8, 0, 5) };
        filters.Children.Add(FilterField(_episodeLabel, _episode, 125));
        filters.Children.Add(FilterField(_difficultyLabel, _difficulty, 145));
        filters.Children.Add(FilterField(_zoneLabel, _zone, 195));
        filters.Children.Add(FilterField(_sectionLabel, _section, 135));
        top.Children.Add(filters);
        var searchRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        searchRow.ColumnDefinitions.Add(new ColumnDefinition());
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var searchField = new StackPanel(); searchField.Children.Add(_searchLabel); searchField.Children.Add(_search);
        searchRow.Children.Add(searchField); Grid.SetColumn(_reset, 1); _reset.Margin = new Thickness(8, 0, 0, 0);
        _reset.VerticalAlignment = VerticalAlignment.Bottom; searchRow.Children.Add(_reset); top.Children.Add(searchRow);
        top.Children.Add(_count); layout.Children.Add(top);

        var table = new Grid { Margin = new Thickness(8) };
        table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        table.RowDefinitions.Add(new RowDefinition());
        // Match the scroll bar gutter so headers remain aligned even on short pages.
        _header.Margin = new Thickness(0, 0, 10, 0);
        table.Children.Add(_header);
        _scroll.Content = _rows; Grid.SetRow(_scroll, 1); table.Children.Add(_scroll);
        var card = new Border { Background = BrushOf("#142234"), CornerRadius = new CornerRadius(10), Child = table };
        Grid.SetRow(card, 1); layout.Children.Add(card);
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        footer.Children.Add(_previous); _pageLabel.VerticalAlignment = VerticalAlignment.Center;
        _pageLabel.Margin = new Thickness(12, 0, 12, 0); footer.Children.Add(_pageLabel); footer.Children.Add(_next);
        Grid.SetRow(footer, 2); layout.Children.Add(footer); Content = layout;

        _episode.SelectionChanged += (_, _) => { if (_ready) { _ready = false; try { FillZones(Key(_zone)); } finally { _ready = true; } ApplyFilters(); } };
        foreach (var box in new[] { _difficulty, _zone, _section }) box.SelectionChanged += (_, _) => { if (_ready) ApplyFilters(); };
        _search.TextChanged += (_, _) => { if (_ready) ApplyFilters(); };
        _reset.Click += (_, _) => Reset();
        _previous.Click += (_, _) => { if (_page > 0) { _page--; RenderPage(); } };
        _next.Click += (_, _) => { if (_page + 1 < DropTableCatalog.PageCount(_filtered.Length)) { _page++; RenderPage(); } };
        RefreshLanguage();
    }

    private static Brush BrushOf(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;
    private static TextBlock Text(string text, string color, double size = 13, bool bold = false) => new()
    {
        Text = text, Foreground = BrushOf(color), FontSize = size, TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center
    };
    private static Button ActionButton() => new() { Height = 32, Margin = new Thickness(0), Padding = new Thickness(10, 0, 10, 0), HorizontalContentAlignment = HorizontalAlignment.Center };
    private static StackPanel FilterField(TextBlock label, ComboBox box, double width)
    {
        var panel = new StackPanel { Width = width, Margin = new Thickness(0, 0, 8, 4) };
        box.Height = 32; box.DisplayMemberPath = nameof(Choice.Label);
        panel.Children.Add(label); panel.Children.Add(box); return panel;
    }
    private static string? Key(ComboBox box) => (box.SelectedItem as Choice)?.Key;
    private int? Episode => int.TryParse(Key(_episode), out int n) ? n : null;
    private static void Fill(ComboBox box, IEnumerable<Choice> choices, string? selected)
    {
        var values = new[] { new Choice(null, Loc.T("Drops.Any")) }.Concat(choices).ToArray();
        box.ItemsSource = values;
        box.SelectedIndex = Math.Max(0, Array.FindIndex(values, v => v.Key == selected));
    }
    private void FillZones(string? selected) => Fill(_zone,
        _catalog.Zones(Episode).Select(z => new Choice(z, FarmObjectiveCatalog.ZoneName(z))), selected);

    internal void RefreshLanguage()
    {
        string? ep = _ready ? Key(_episode) : "1", difficulty = _ready ? Key(_difficulty) : "Ultimate";
        string? zone = Key(_zone), section = Key(_section);
        _ready = false;
        try
        {
            _title.Text = Loc.T("Farm.Title"); _note.Text = Loc.T("Farm.RateNote"); _zoneNote.Text = Loc.T("Farm.ZoneNote");
            _episodeLabel.Text = Loc.T("Drops.Episode"); _difficultyLabel.Text = Loc.T("Drops.Difficulty");
            _zoneLabel.Text = Loc.T("Farm.Zone"); _sectionLabel.Text = Loc.T("Farm.Section"); _searchLabel.Text = Loc.T("Farm.Search");
            _reset.Content = Loc.T("Farm.Reset"); _previous.Content = "‹";
            _next.Content = "›";
            System.Windows.Automation.AutomationProperties.SetName(_previous, Loc.T("Drops.Previous"));
            System.Windows.Automation.AutomationProperties.SetName(_next, Loc.T("Drops.Next"));
            Fill(_episode, new[] { new Choice("1", Loc.T("Drops.Episode") + " I"), new Choice("2", Loc.T("Drops.Episode") + " II") }, ep);
            Fill(_difficulty, DropPresentation.Difficulties.Select(d => new Choice(d, Loc.T("Drops.Difficulty." + d))), difficulty);
            FillZones(zone); Fill(_section, GameConstants.Sections.Select(s => new Choice(s, s)), section);
            _header.Children.Clear(); _header.ColumnDefinitions.Clear(); DefineColumns(_header);
            Cell(_header, Text(Loc.T("Drops.Enemy"), "#ACC2D6", 12, true), 0);
            Cell(_header, Text(Loc.T("Farm.Section"), "#ACC2D6", 12, true), 1);
            Cell(_header, Text(Loc.T("Farm.Item"), "#ACC2D6", 12, true), 2);
            Cell(_header, Text(Loc.T("Drops.UnitRate"), "#ACC2D6", 12, true), 3);
        }
        finally { _ready = true; }
        ApplyFilters(resetPage: false);
    }

    private void Reset()
    {
        _ready = false;
        try { _episode.SelectedIndex = 0; _difficulty.SelectedIndex = 0; FillZones(null); _section.SelectedIndex = 0; _search.Clear(); }
        finally { _ready = true; }
        ApplyFilters();
    }
    private void ApplyFilters(bool resetPage = true)
    {
        _filtered = _catalog.Filter(Episode, Key(_difficulty), Key(_zone), Key(_section), _search.Text);
        if (resetPage) _page = 0;
        _page = Math.Clamp(_page, 0, DropTableCatalog.PageCount(_filtered.Length) - 1);
        _count.Text = Loc.F("Drops.FilteredCount", _filtered.Length, _catalog.Rows.Count);
        RenderPage();
    }
    private static void DefineColumns(Grid grid)
    {
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
    }
    private static void Cell(Grid grid, FrameworkElement element, int col)
    {
        element.Margin = new Thickness(6, 3, 5, 3); Grid.SetColumn(element, col); grid.Children.Add(element);
    }
    private void RenderPage()
    {
        _rows.Children.Clear();
        if (_filtered.Length == 0) _rows.Children.Add(Text(Loc.T("Drops.NoMatches"), "#ACC2D6"));
        bool french = Loc.Language == "fr";
        foreach (var group in DropTableCatalog.Page(_filtered, _page).GroupBy(r => (r.Reference.Episode, r.Reference.Difficulty, r.Zone)))
        {
            var label = Text($"{Loc.T("Drops.Episode")} {group.Key.Episode} · {Loc.T("Drops.Difficulty." + group.Key.Difficulty)} · {FarmObjectiveCatalog.ZoneName(group.Key.Zone)}",
                DropPresentation.DifficultyColor(group.Key.Difficulty), 13, true);
            _rows.Children.Add(new Border { Background = BrushOf("#20394A"), CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 5, 7, 5), Margin = new Thickness(0, 6, 0, 3), Child = label });
            foreach (var row in group)
            {
                var r = row.Reference;
                var grid = new Grid(); DefineColumns(grid);
                Cell(grid, DropLink.Text(r.Source, r.IsEnemySource ? "#63D8F0" : "#D9E7F5", r.IsEnemySource ? () => EnemyRequested?.Invoke(r) : null), 0);
                var sid = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                sid.Children.Add(new SectionIdIcon { SectionId = r.SectionId, Width = 15, Height = 15, Margin = new Thickness(0, 0, 5, 0) });
                sid.Children.Add(Text(r.SectionId, r.SectionColor, 12)); Cell(grid, sid, 1);
                var item = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var link = DropLink.Text(_catalog.DisplayItemName(row, french), "#63D8F0", () => ItemRequested?.Invoke(r), bold: true);
                var code = Text(r.ItemId, "#9CB5CB", 10);
                item.Children.Add(link); item.Children.Add(code);
                if (r.IsAcquisitionUnconfirmed) item.Children.Add(Text("⚠ " + r.AcquisitionWarning, "#EBC886", 11));
                Cell(grid, item, 2);
                var rate = Text(r.DisplayRate, "#EBC886", 12); Cell(grid, rate, 3);
                _rows.Children.Add(new Border { BorderBrush = BrushOf("#24374C"), BorderThickness = new Thickness(0, 0, 0, 1), Child = grid });
            }
        }
        int pages = DropTableCatalog.PageCount(_filtered.Length);
        _pageLabel.Text = Loc.F("Drops.Page", _page + 1, pages);
        _previous.IsEnabled = _page > 0; _next.IsEnabled = _page + 1 < pages;
        _scroll.ScrollToTop();
    }
}
