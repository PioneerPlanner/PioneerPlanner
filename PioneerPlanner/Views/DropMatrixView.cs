using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal static class DropLink
{
    internal static Brush BrushOf(string value) => (Brush)new BrushConverter().ConvertFromString(value)!;
    internal static TextBlock Text(string text, string color, Action? open = null, bool bold = false, double size = 13)
    {
        var block = new TextBlock { Foreground = BrushOf(color), FontSize = size, TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        if (open == null) block.Text = text;
        else
        {
            var link = new Hyperlink(new Run(text)) { Foreground = BrushOf(color), TextDecorations = TextDecorations.Underline };
            link.Click += (_, _) => open(); block.Inlines.Add(link);
        }
        return block;
    }
}

internal enum FarmPage { Table, Collection, Goals }

// Both visible views use the same immutable catalogue. Each keeps its own filters and
// scroll state; a reference opens the existing independent modeless preview.
internal sealed class DropTableWorkspace : UserControl
{
    internal event Action<DropReference>? EnemyRequested;
    internal event Action<DropReference>? ItemRequested;
    private readonly DropMatrixView _matrix, _collectionView;
    private readonly TabItem _matrixTab, _collectionTab;
    private readonly TabControl _tabs;
    internal event Action? PageChanged;
    internal FarmPage CurrentPage => _tabs.SelectedItem == _matrixTab ? FarmPage.Table :
        _collectionView.ShowingObjectives ? FarmPage.Goals : FarmPage.Collection;

    internal void Navigate(FarmPage target)
    {
        if (target == FarmPage.Table) { _tabs.SelectedItem = _matrixTab; return; }
        _tabs.SelectedItem = _collectionTab;
        _collectionView.ShowObjectives(target == FarmPage.Goals);
    }

    internal DropTableWorkspace(DropTableCatalog catalog, FarmCollection? collection = null)
    {
        collection ??= new FarmCollection();
        _matrix = new DropMatrixView(catalog);
        _collectionView = new DropMatrixView(catalog, collection);
        _matrix.EnemyRequested += r => EnemyRequested?.Invoke(r);
        _matrix.ItemRequested += r => ItemRequested?.Invoke(r);
        _collectionView.EnemyRequested += r => EnemyRequested?.Invoke(r);
        _collectionView.ItemRequested += r => ItemRequested?.Invoke(r);
        _collectionTab = new TabItem { Content = _collectionView, MinWidth = 160, MinHeight = 42,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        _matrixTab = new TabItem { Content = _matrix, MinWidth = 160, MinHeight = 42,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        var tabs = new TabControl { Margin = new Thickness(12, 8, 12, 8), Background = DropLink.BrushOf("#0B1220"), BorderBrush = DropLink.BrushOf("#304B63"),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        IntegratedTabs.Apply(tabs);
        tabs.Items.Add(_matrixTab); tabs.Items.Add(_collectionTab); tabs.SelectedIndex = 0;
        _tabs = tabs;
        _tabs.SelectionChanged += (_, e) => { if (e.OriginalSource == _tabs) PageChanged?.Invoke(); };
        _collectionView.ObjectivesChanged += () => PageChanged?.Invoke();
        Content = tabs;
        UpdateHeaders();
    }
    internal void NavigateToObjective(string id)
    {
        _tabs.SelectedItem = _collectionTab;
        _collectionView.NavigateToObjective(id);
    }
    private void UpdateHeaders() { _matrixTab.Header = Loc.T("Farm.Matrix"); _collectionTab.Header = Loc.T("Farm.Collection"); }
    internal void RefreshLanguage() { UpdateHeaders(); _matrix.RefreshLanguage(); _collectionView.RefreshLanguage(); }
}

internal sealed class DropMatrixView : UserControl
{
    private sealed record Choice(string Key, string Label);
    // Public properties let WPF bind the prebuilt, unique per-cell visual.
    internal sealed record VisualRow(DropMatrixRow? Model, FrameworkElement[] Cells);
    private readonly DropTableCatalog _catalog;
    private readonly FarmCollection? _collection;
    private readonly FarmCollectionMarks? _marks;
    private readonly FarmObjectivesView? _objectives;
    private readonly Button _objectivesButton = new() { Height = 32, Padding = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 0, 4) };
    private readonly WrapPanel _filters = new() { Margin = new Thickness(0, 6, 0, 4) };
    private readonly TextBlock _goalsHeading = DropLink.Text("", "#E1ECF7", bold: true, size: 26);
    private bool _showObjectives;
    internal bool ShowingObjectives => _showObjectives;
    internal event Action? ObjectivesChanged;
    private readonly ComboBox _status = new();
    private readonly TextBlock _statusLabel = DropLink.Text("", "#9CB5CB", size: 12);
    private readonly TextBlock _progress = DropLink.Text("", "#63D8F0", bold: true, size: 12);
    private readonly TextBlock[] _sectionProgress = new TextBlock[GameConstants.Sections.Length];
    private CollectionFilter Status => Enum.TryParse<CollectionFilter>(Key(_status), out var value) ? value : CollectionFilter.All;
    private readonly ComboBox _episode = new(), _difficulty = new(), _zone = new();
    private readonly TextBlock _title = DropLink.Text("", "#E1ECF7", bold: true, size: 26),
        _note = DropLink.Text("", "#EBC886", size: 12), _hint = DropLink.Text("", "#9CB5CB", size: 11),
        _count = DropLink.Text("", "#63D8F0", bold: true), _episodeLabel = DropLink.Text("", "#9CB5CB", size: 12),
        _difficultyLabel = DropLink.Text("", "#9CB5CB", size: 12), _zoneLabel = DropLink.Text("", "#9CB5CB", size: 12);
    private readonly Button _reset = new() { Height = 32, Padding = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 4) };
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, CanUserDeleteRows = false,
        CanUserReorderColumns = false, CanUserSortColumns = false, CanUserResizeRows = false,
        HeadersVisibility = DataGridHeadersVisibility.Column, FrozenColumnCount = 1,
        GridLinesVisibility = DataGridGridLinesVisibility.None, SelectionUnit = DataGridSelectionUnit.Cell,
        EnableRowVirtualization = false, EnableColumnVirtualization = false,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Background = DropLink.BrushOf("#142234"), BorderBrush = DropLink.BrushOf("#304B63"), BorderThickness = new Thickness(1),
        RowBackground = DropLink.BrushOf("#142234"), AlternatingRowBackground = DropLink.BrushOf("#142234"),
        Foreground = DropLink.BrushOf("#E1ECF7"), RowHeaderWidth = 0,
    };
    private bool _ready;
    internal event Action<DropReference>? EnemyRequested;
    internal event Action<DropReference>? ItemRequested;
    internal DropMatrixView(DropTableCatalog catalog, FarmCollection? collection = null)
    {
        _catalog = catalog; _collection = collection;
        if (collection != null) _marks = new FarmCollectionMarks(collection);
        var layout = new Grid { Margin = new Thickness(8, 8, 8, 8) };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); layout.RowDefinitions.Add(new RowDefinition());
        var top = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        top.Children.Add(_title); top.Children.Add(_note); top.Children.Add(_hint);
        var filters = _filters;
        filters.Children.Add(Field(_episodeLabel, _episode, 125)); filters.Children.Add(Field(_difficultyLabel, _difficulty, 145));
        filters.Children.Add(Field(_zoneLabel, _zone, 195));
        if (collection != null)
        {
            _status.IsEnabled = collection.LoadError == null;
            filters.Children.Add(Field(_statusLabel, _status, 180));
        }
        filters.Children.Add(_reset);
        if (collection != null)
        {
            _goalsHeading.Visibility = Visibility.Collapsed;
            _goalsHeading.Margin = new Thickness(0, 0, 12, 4);
            filters.Children.Add(_goalsHeading);
            filters.Children.Add(_objectivesButton);
            _objectives = new FarmObjectivesView(catalog, collection) { Visibility = Visibility.Collapsed };
            _objectives.ItemRequested += r => ItemRequested?.Invoke(r);
            _objectives.EnemyRequested += r => EnemyRequested?.Invoke(r);
            _objectivesButton.Click += (_, _) => ShowObjectives(!_showObjectives);
        }
        top.Children.Add(filters);
        if (collection != null) top.Children.Add(_progress);
        top.Children.Add(_count); layout.Children.Add(top);
        Grid.SetRow(_grid, 1); layout.Children.Add(_grid);
        if (_objectives != null) { Grid.SetRow(_objectives, 1); layout.Children.Add(_objectives); }
        Content = layout;
        ConfigureGrid();
        _episode.SelectionChanged += (_, _) => { if (_ready) { _ready = false; try { FillZones(Key(_zone)); } finally { _ready = true; } Render(); } };
        _difficulty.SelectionChanged += (_, _) => { if (_ready) Render(); };
        _zone.SelectionChanged += (_, _) => { if (_ready) Render(); };
        _status.SelectionChanged += (_, _) => { if (_ready) Render(); };
        _reset.Click += (_, _) => SetFilters("1", "Ultimate", "Forest", CollectionFilter.All);
        if (collection != null) collection.Changed += _ =>
        {
            // Marks update first. Rebuild only if a filtered row can disappear.
            if (Status == CollectionFilter.All) UpdateProgress();
            else Render();
        };
        RefreshLanguage();
    }
    internal void NavigateToObjective(string id)
    {
        ShowObjectives(true);
        _objectives?.NavigateToObjective(id);
    }
    internal void ShowObjectives(bool show)
    {
        if (_objectives == null || _collection == null) return;
        _showObjectives = show;
        _grid.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        _objectives.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _count.Visibility = _progress.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        _title.Visibility = _note.Visibility = _hint.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        _goalsHeading.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        foreach (UIElement field in _filters.Children)
            if (field != _objectivesButton && field != _goalsHeading) field.Visibility = _title.Visibility;
        _episode.IsEnabled = _difficulty.IsEnabled = _zone.IsEnabled = _reset.IsEnabled = !show;
        _status.IsEnabled = !show && _collection.LoadError == null;
        UpdateObjectivesButton();
        if (show) _objectives.RefreshGoals();
        ObjectivesChanged?.Invoke();
    }
    private void UpdateObjectivesButton()
    {
        if (_collection == null) return;
        var progress = CollectionProgress.CountPriorities(_catalog.UniqueItems, _collection);
        _objectivesButton.Content = _showObjectives ? Loc.T("Farm.GoalsBack") : Loc.F("Farm.GoalsButton", progress.Total - progress.Owned);
    }
    private static StackPanel Field(TextBlock label, ComboBox box, double width)
    {
        var panel = new StackPanel { Width = width, Margin = new Thickness(0, 0, 8, 4) };
        box.DisplayMemberPath = nameof(Choice.Label); box.Height = 32;
        panel.Children.Add(label); panel.Children.Add(box); return panel;
    }
    private static string? Key(ComboBox box) => (box.SelectedItem as Choice)?.Key;
    private static void Fill(ComboBox box, IEnumerable<Choice> choices, string? key)
    {
        var values = choices.ToArray(); box.ItemsSource = values;
        box.SelectedIndex = values.Length == 0 ? -1 : Math.Max(0, Array.FindIndex(values, v => v.Key == key));
    }
    private int Episode => Key(_episode) == "2" ? 2 : 1;
    private void FillZones(string? selected) => Fill(_zone, _catalog.Zones(Episode).Select(z => new Choice(z, FarmObjectiveCatalog.ZoneName(z))), selected);
    private void SetFilters(string? episode, string? difficulty, string? zone, CollectionFilter? status = null)
    {
        _ready = false;
        try
        {
            Fill(_episode, new[] { new Choice("1", Loc.T("Drops.Episode") + " I"), new Choice("2", Loc.T("Drops.Episode") + " II") }, episode);
            Fill(_difficulty, DropPresentation.Difficulties.Select(d => new Choice(d, Loc.T("Drops.Difficulty." + d))), difficulty);
            FillZones(zone);
            if (_collection != null)
                Fill(_status, Enum.GetValues<CollectionFilter>().Select(f => new Choice(f.ToString(), Loc.T("Farm.Status." + f))), (status ?? Status).ToString());
        }
        finally { _ready = true; }
        Render();
    }
    internal void RefreshLanguage()
    {
        _title.Text = Loc.T(_collection == null ? "Farm.Title" : "Farm.Collection"); _note.Text = Loc.T("Farm.RateNote");
        _hint.Text = Loc.T("Farm.MatrixHint") + " " + Loc.T("Farm.ZoneNote");
        if (_collection != null) _hint.Text += " " + (_collection.LoadError == null ? Loc.T("Farm.CollectionHint") + " " + Loc.T("Farm.PriorityHint") : Loc.T("Farm.CollectionUnavailable"));
        _goalsHeading.Text = Loc.T("Farm.GoalsTitle");
        _statusLabel.Text = Loc.T("Farm.Status");
        _episodeLabel.Text = Loc.T("Drops.Episode"); _difficultyLabel.Text = Loc.T("Drops.Difficulty"); _zoneLabel.Text = Loc.T("Farm.Zone");
        _reset.Content = Loc.T("Farm.Reset"); _grid.Columns[0].Header = Loc.T("Drops.Enemy");
        SetFilters(Key(_episode) ?? "1", Key(_difficulty) ?? "Ultimate", Key(_zone) ?? "Forest");
        _objectives?.RefreshLanguage();
        UpdateObjectivesButton();
    }
    private static Brush Tint(int index, double fraction)
    {
        var c = (Color)ColorConverter.ConvertFromString(GameConstants.SectionColors[index])!;
        static byte Mix(byte start, byte end, double f) => (byte)Math.Round(start + (end - start) * f);
        return new SolidColorBrush(Color.FromRgb(Mix(20, c.R, fraction), Mix(34, c.G, fraction), Mix(52, c.B, fraction)));
    }
    // Lightened section-name colours for contrast on the tinted matrix header.
    // The insignia and cell tints retain the canonical Section ID colours.
    private static readonly string[] HeaderTextColors = { "#57D4B1", "#8FD463", "#73D0FF", "#94AFFF", "#C7A7FF", "#F4A1D3", "#FF8E8E", "#FFAC61", "#F3D54E", "#F0F4FA" };
    private void ConfigureGrid()
    {
        // Stretch the visual content inside cells; selection must not obscure the ID colors.
        var cell = new Style(typeof(DataGridCell));
        cell.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        cell.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        cell.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        cell.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        cell.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.ContentSourceProperty, "Content");
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
        border.AppendChild(presenter);
        cell.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(DataGridCell)) { VisualTree = border }));
        _grid.CellStyle = cell;
        _grid.Columns.Add(Column(0, Loc.T("Drops.Enemy"), DropLink.BrushOf("#20394A"), true));
        for (int i = 0; i < GameConstants.Sections.Length; i++)
        {
            var header = SectionIdIcon.Badge(GameConstants.Sections[i], 16);
            header.HorizontalAlignment = HorizontalAlignment.Center;
            // Preserve each section hue while improving its text contrast.
            if (header.Children[1] is TextBlock sectionName) sectionName.Foreground = DropLink.BrushOf(HeaderTextColors[i]);
            if (_collection == null) _grid.Columns.Add(Column(i + 1, header, Tint(i, 0.30), false));
            else
            {
                var group = new StackPanel(); group.Children.Add(header);
                var progress = DropLink.Text("", "#D9E7F5", size: 11); progress.TextAlignment = TextAlignment.Center;
                _sectionProgress[i] = progress; group.Children.Add(progress);
                _grid.Columns.Add(Column(i + 1, group, Tint(i, 0.30), false));
            }
        }
        // Set after the columns exist (the initial value may be coerced).
        _grid.FrozenColumnCount = 1;
    }
    private static DataGridTemplateColumn Column(int index, object header, Brush background, bool first)
    {
        var element = new FrameworkElementFactory(typeof(ContentPresenter));
        element.SetBinding(ContentPresenter.ContentProperty, new Binding($"Cells[{index}]") { Mode = BindingMode.OneWay });
        var template = new DataTemplate { VisualTree = element };
        var style = new Style(typeof(DataGridColumnHeader));
        style.Setters.Add(new Setter(Control.BackgroundProperty, background));
        style.Setters.Add(new Setter(Control.ForegroundProperty, DropLink.BrushOf("#E1ECF7")));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(5, 9, 5, 9)));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, DropLink.BrushOf("#304B63")));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 1, 1)));
        return new DataGridTemplateColumn { Header = header, HeaderStyle = style, CellTemplate = template,
            CanUserSort = false, Width = first ? new DataGridLength(145) : new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = first ? 125 : 118 };
    }
    private static Border Cell(FrameworkElement child, Brush background) => new()
    {
        Child = child, Background = background, Padding = new Thickness(6, 7, 6, 7),
        BorderBrush = DropLink.BrushOf("#304B63"), BorderThickness = new Thickness(0, 0, 1, 1)
    };
    internal VisualRow BuildVisual(DropMatrixRow row)
    {
        var source = row.Source;
        var elements = new FrameworkElement[GameConstants.Sections.Length + 1];
        var name = DropLink.Text(source.Source, row.Rare ? "#F18C8C" : "#D9E7F5",
            source.IsEnemySource ? () => EnemyRequested?.Invoke(source) : null, bold: true);
        if (!source.IsEnemySource) name.VerticalAlignment = VerticalAlignment.Top;
        elements[0] = Cell(name, DropLink.BrushOf("#192B3D"));
        bool french = Loc.Language == "fr";
        for (int i = 0; i < row.Cells.Count; i++)
        {
            var background = Tint(i, row.Cells[i].Count == 0 ? 0.06 : 0.19);
            var entries = new StackPanel { VerticalAlignment = source.IsEnemySource ? VerticalAlignment.Center : VerticalAlignment.Top };
            if (row.Cells[i].Count == 0)
            {
                var empty = DropLink.Text("—", "#8295A8"); empty.TextAlignment = TextAlignment.Center;
                entries.Children.Add(empty);
            }
            foreach (var item in row.Cells[i])
            {
                var reference = item.Reference;
                if (entries.Children.Count > 0) entries.Children.Add(new Border { Height = 1, Background = DropLink.BrushOf("#526379"), Margin = _marks == null ? new Thickness(0, 5, 0, 5) : new Thickness(0) });
                // A box source can contain several distinct items. Give each its
                // own background so one acquired drop never dims its neighbours.
                var content = _marks == null ? entries : new StackPanel();
                var link = DropLink.Text(_catalog.DisplayItemName(item, french), "#EAF4FF", () => ItemRequested?.Invoke(reference), bold: true, size: 12);
                link.TextAlignment = TextAlignment.Center;
                if (_marks == null) content.Children.Add(link);
                else
                {
                    var title = new DockPanel { LastChildFill = true };
                    var star = _marks.CreatePriority(item.Item.Id, item.ItemName(french));
                    DockPanel.SetDock(star, Dock.Left); title.Children.Add(star); title.Children.Add(link);
                    content.Children.Add(title);
                }
                var rate = DropLink.Text(reference.DisplayRate, "#F5D99A", size: 12); rate.TextAlignment = TextAlignment.Center;
                if (_marks == null) content.Children.Add(rate);
                else
                {
                    var entry = new Border { Child = content, Background = background, Padding = new Thickness(6, 6, 6, 6) };
                    content.Children.Add(_marks.Create(item.Item.Id, item.ItemName(french), entry, background, link, rate));
                    entries.Children.Add(entry);
                }
                if (reference.IsAcquisitionUnconfirmed)
                {
                    var warning = DropLink.Text(Loc.T("Farm.Unconfirmed"), "#FFD38A", size: 11);
                    warning.TextAlignment = TextAlignment.Center; content.Children.Add(warning);
                }
            }
            var cell = Cell(entries, background);
            if (_marks != null && row.Cells[i].Count > 0) cell.Padding = new Thickness(0);
            elements[i + 1] = cell;
            var ids = row.Cells[i].Select(item => item.Item.Id).Distinct(StringComparer.Ordinal).ToArray();
            if (_marks != null && _collection != null && ids.Length > 0)
            {
                var muted = DropLink.BrushOf(FarmCollectionMarks.OwnedBackground);
                void RefreshCell() => cell.Background = ids.All(_collection.IsOwned) ? muted : background;
                foreach (string id in ids) _marks.Track(id, RefreshCell);
            }
        }
        return new VisualRow(row, elements);
    }
    // A header is a visual row only: never a drop reference or a clickable source.
    // Keeping it in the same grid preserves the frozen column and the ID alignment.
    private static VisualRow BuildSectionHeader(bool enemies, int count)
    {
        var cells = new FrameworkElement[GameConstants.Sections.Length + 1];
        var background = DropLink.BrushOf("#101D2D");
        var accent = DropLink.BrushOf(enemies ? "#63D8F0" : "#EBC886");
        for (int i = 0; i < cells.Length; i++)
        {
            var label = DropLink.Text(i == 0 ? Loc.F(enemies ? "Farm.MatrixEnemies" : "Farm.MatrixBoxes", count) : "",
                enemies ? "#63D8F0" : "#EBC886", bold: true, size: 12);
            cells[i] = new Border
            {
                Child = label, Background = background, Padding = new Thickness(6, 8, 6, 8),
                BorderBrush = accent, BorderThickness = new Thickness(0, 2, 0, 1)
            };
        }
        return new VisualRow(null, cells);
    }
    internal VisualRow[] BuildRows(IReadOnlyList<DropMatrixRow> rows)
    {
        var result = new List<VisualRow>();
        foreach (bool enemies in new[] { true, false })
        {
            var section = rows.Where(r => r.Source.IsEnemySource == enemies).ToArray();
            if (section.Length == 0) continue;
            result.Add(BuildSectionHeader(enemies, section.Length));
            result.AddRange(section.Select(BuildVisual));
        }
        return result.ToArray();
    }
    private void UpdateProgress()
    {
        if (_collection == null) return;
        string difficulty = Key(_difficulty) ?? "Ultimate", zone = Key(_zone) ?? "";
        var all = CollectionProgress.Count(_catalog.UniqueItems, _collection);
        var episode = CollectionProgress.Count(_catalog.Filter(Episode), _collection);
        var level = CollectionProgress.Count(_catalog.Filter(Episode, difficulty), _collection);
        var areaRows = _catalog.Filter(Episode, difficulty, zone);
        var area = CollectionProgress.Count(areaRows, _collection);
        string Format(CollectionProgress p) => Loc.F("Farm.ProgressValue", p.Owned, p.Total, p.Percent);
        var priorities = CollectionProgress.CountPriorities(_catalog.UniqueItems, _collection);
        UpdateObjectivesButton();
        _progress.Text = Loc.F("Farm.ProgressSummary", Format(all), Format(episode), Format(level), Format(area))
            + "   ·   " + Loc.F("Farm.PrioritySummary", priorities.Total - priorities.Owned, priorities.Total);
        for (int i = 0; i < GameConstants.Sections.Length; i++)
        {
            string section = GameConstants.Sections[i];
            _sectionProgress[i].Text = Format(CollectionProgress.Count(areaRows.Where(r => r.Reference.SectionId == section), _collection));
        }
        if (_collection.LoadError != null)
        {
            _progress.Text = Loc.T("Farm.CollectionUnavailable");
            foreach (var label in _sectionProgress) label.Text = "—";
        }
    }
    private void Render()
    {
        var rows = _catalog.Matrix(Episode, Key(_difficulty) ?? "Ultimate", Key(_zone) ?? "");
        if (_collection != null) rows = CollectionProgress.Filter(rows, _collection, Status);
        UpdateProgress();
        _count.Text = rows.Length == 0 ? Loc.T("Drops.NoMatches") : Loc.F("Farm.MatrixCount", rows.Length, rows.Sum(r => r.Cells.Sum(c => c.Count)));
        _marks?.Clear();
        _grid.ItemsSource = BuildRows(rows);
    }
}
