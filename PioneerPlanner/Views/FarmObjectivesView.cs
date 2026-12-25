using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

// Independent of the matrix filters. All source rows for the selected exact
// item are displayed; the only source filter is the optional Section ID.
internal sealed class FarmObjectivesView : UserControl
{
    private sealed record Choice(string Key, string Label);
    private readonly DropTableCatalog _catalog;
    private readonly FarmCollection _collection;
    private readonly ListBox _goals = new() { Background = DropLink.BrushOf("#142234"), Foreground = DropLink.BrushOf("#E1ECF7") };
    private readonly ComboBox _picker = new() { DisplayMemberPath = nameof(Choice.Label), Height = 32, IsTextSearchEnabled = true };
    private readonly ComboBox _section = new() { DisplayMemberPath = nameof(Choice.Label), Height = 32, MinWidth = 140 };
    private readonly CheckBox _includeOwned = new() { Foreground = DropLink.BrushOf("#EAF4FF"), Margin = new Thickness(0, 6, 0, 8), IsChecked = false };
    private readonly Button _add = ActionButton(), _remove = ActionButton();
    private readonly CheckBox _owned = new() { Foreground = DropLink.BrushOf("#EAF4FF"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
    private readonly CheckBox _bestRate = new() { Foreground = DropLink.BrushOf("#EAF4FF"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    private readonly TextBlock _scope = DropLink.Text("", "#9CB5CB", size: 12), _note = DropLink.Text("", "#EBC886", size: 11),
        _summary = DropLink.Text("", "#63D8F0", bold: true), _selection = DropLink.Text("", "#9CB5CB", size: 12),
        _sectionLabel = DropLink.Text("", "#9CB5CB", size: 12), _pickerLabel = DropLink.Text("", "#9CB5CB", size: 12),
        _sourceCount = DropLink.Text("", "#63D8F0", bold: true, size: 12);
    private readonly StackPanel _itemHeading = new(), _rows = new();
    private readonly Grid _headers = new() { Margin = new Thickness(3, 0, 15, 0) };
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Visible, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private bool _ready;
    internal event Action<DropReference>? EnemyRequested;
    internal event Action<DropReference>? ItemRequested;
    internal DropTableRow[] VisibleSources { get; private set; } = Array.Empty<DropTableRow>();
    internal string? SelectedId => Key(_goals);

    internal FarmObjectivesView(DropTableCatalog catalog, FarmCollection collection)
    {
        _catalog = catalog; _collection = collection;
        Foreground = DropLink.BrushOf("#EAF4FF");
        // Local styling only: the other lists and matrix checkboxes are unaffected.
        _goals.BorderBrush = DropLink.BrushOf("#304B63");
        _goals.ItemContainerStyle = GoalItemStyle();
        ScrollViewer.SetHorizontalScrollBarVisibility(_goals, ScrollBarVisibility.Disabled);
        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Choice.Label)));
        label.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        _goals.ItemTemplate = new DataTemplate { VisualTree = label };
        TextSearch.SetTextPath(_goals, nameof(Choice.Label));
        var root = new Grid { Margin = new Thickness(8) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition());
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        header.Children.Add(_scope); header.Children.Add(_note); header.Children.Add(_summary); root.Children.Add(header);
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 215, MaxWidth = 320 });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        var left = new Grid { Margin = new Thickness(0, 0, 8, 0) };
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); left.RowDefinitions.Add(new RowDefinition());
        var tools = new StackPanel(); tools.Children.Add(_pickerLabel); tools.Children.Add(_picker); tools.Children.Add(_add); tools.Children.Add(_includeOwned);
        left.Children.Add(tools); Grid.SetRow(_goals, 1); left.Children.Add(_goals); body.Children.Add(left);
        var right = new Grid(); right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); right.RowDefinitions.Add(new RowDefinition());
        var controls = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        controls.Children.Add(_itemHeading); controls.Children.Add(_selection);
        var actions = new WrapPanel { Margin = new Thickness(0, 5, 0, 5) };
        actions.Children.Add(_remove); actions.Children.Add(_owned);
        var sectionField = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _sectionLabel.Margin = new Thickness(8, 0, 6, 0); sectionField.Children.Add(_sectionLabel); sectionField.Children.Add(_section); actions.Children.Add(sectionField); actions.Children.Add(_bestRate);
        controls.Children.Add(actions); controls.Children.Add(_sourceCount); controls.Children.Add(_headers); right.Children.Add(controls);
        _scroll.Content = _rows; Grid.SetRow(_scroll, 1); right.Children.Add(_scroll); Grid.SetColumn(right, 1); body.Children.Add(right);
        Grid.SetRow(body, 1); root.Children.Add(body); Content = root;
        _goals.SelectionChanged += (_, _) => { if (_ready) RenderSources(); };
        _picker.SelectionChanged += (_, _) => { if (_ready) UpdateActions(); };
        _section.SelectionChanged += (_, _) => { if (_ready) RenderSources(); };
        _includeOwned.Click += (_, _) => RefreshGoals();
        _bestRate.Click += (_, _) => RenderSources();
        _add.Click += (_, _) =>
        {
            var id = Key(_picker);
            if (id == null || !Change(() => _collection.SetPriority(id, true))) return;
            if (_collection.IsOwned(id)) _includeOwned.IsChecked = true;
            RefreshGoals(id);
            _picker.SelectedIndex = -1;
        };
        _remove.Click += (_, _) => { if (SelectedId is { } id) Change(() => _collection.SetPriority(id, false)); };
        _owned.Click += (_, _) => { if (SelectedId is { } id) Change(() => _collection.SetOwned(id, _owned.IsChecked == true)); };
        _collection.Changed += _ => { if (Visibility == Visibility.Visible) RefreshGoals(); };
        RefreshLanguage();
    }
    private static Style GoalItemStyle()
    {
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(Control.ForegroundProperty, DropLink.BrushOf("#EAF4FF")));
        style.Setters.Add(new Setter(Control.BackgroundProperty, DropLink.BrushOf("#142234")));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 6, 8, 6)));
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, DropLink.BrushOf("#203B50")));
        style.Triggers.Add(hover);
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, DropLink.BrushOf("#24536C")));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, DropLink.BrushOf("#EAF4FF")));
        style.Triggers.Add(selected);
        // Bind the actual border/content to the local style rather than OS selection colors.
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Background)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding(nameof(Control.Padding)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding(nameof(ContentControl.Content)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        content.SetBinding(ContentPresenter.ContentTemplateProperty, new System.Windows.Data.Binding(nameof(ContentControl.ContentTemplate)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        content.SetBinding(ContentPresenter.ContentTemplateSelectorProperty, new System.Windows.Data.Binding(nameof(ContentControl.ContentTemplateSelector)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        content.SetBinding(System.Windows.Documents.TextElement.ForegroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);
        style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = border }));
        return style;
    }
    private static Button ActionButton() => new() { Height = 32, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 4, 5, 4) };
    // Selection values are canonical identifiers, never display labels.
    private static string? Key(System.Windows.Controls.Primitives.Selector selector) => (selector.SelectedItem as Choice)?.Key;
    private static void Fill(System.Windows.Controls.Primitives.Selector selector, Choice[] values, string? key)
    {
        selector.ItemsSource = values;
        selector.SelectedIndex = values.Length == 0 ? -1 : Math.Max(0, Array.FindIndex(values, v => v.Key == key));
    }
    private bool French => Loc.Language == "fr";
    private string Label(DropTableRow row) => row.ItemName(French) + " · " + row.Item.Id;
    internal void RefreshLanguage()
    {
        _scope.Text = Loc.T("Farm.GoalsScope");
        _note.Text = Loc.T("Farm.GoalsRateNote"); _pickerLabel.Text = Loc.T("Farm.GoalsChoose");
        _sectionLabel.Text = Loc.T("Farm.Section"); _includeOwned.Content = Loc.T("Farm.GoalsShowOwned");
        _bestRate.Content = Loc.T("Farm.GoalsBestRate");
        _add.Content = Loc.T("Farm.PriorityAdd"); _remove.Content = Loc.T("Farm.PriorityRemove"); _owned.Content = Loc.T("Farm.Owned");
        _headers.Children.Clear(); _headers.ColumnDefinitions.Clear(); DefineColumns(_headers);
        AddCell(_headers, DropLink.Text(Loc.T("Drops.Episode") + " / " + Loc.T("Farm.Zone"), "#ACC2D6", bold: true, size: 11), 0);
        AddCell(_headers, DropLink.Text(Loc.T("Drops.Enemy"), "#ACC2D6", bold: true, size: 11), 1);
        AddCell(_headers, DropLink.Text(Loc.T("Farm.Section"), "#ACC2D6", bold: true, size: 11), 2);
        AddCell(_headers, DropLink.Text(Loc.T("Drops.UnitRate"), "#ACC2D6", bold: true, size: 11), 3);
        _ready = false;
        try
        {
            // The picker adds a new goal. It must not look like the currently displayed objective.
            string? pending = Key(_picker);
            _picker.ItemsSource = FarmObjectiveCatalog.Items(_catalog, French)
                .Select(r => new Choice(r.Item.Id, Label(r))).ToArray();
            _picker.SelectedItem = _picker.Items.OfType<Choice>().FirstOrDefault(c => c.Key == pending);
            System.Windows.Automation.AutomationProperties.SetName(_picker, _pickerLabel.Text);
            System.Windows.Automation.AutomationProperties.SetName(_goals, Loc.T("Farm.GoalsTitle"));
            System.Windows.Automation.AutomationProperties.SetName(_section, _sectionLabel.Text);
            Fill(_section, new[] { new Choice("", Loc.T("Drops.Any")) }.Concat(GameConstants.Sections.Select(id => new Choice(id, id))).ToArray(), Key(_section));
        }
        finally { _ready = true; }
        RefreshGoals();
    }
    internal void NavigateToObjective(string id)
    {
        if (_collection.IsOwned(id)) _includeOwned.IsChecked = true;
        RefreshGoals(id);
    }
    internal void RefreshGoals(string? preferred = null)
    {
        string? selected = preferred ?? SelectedId;
        var count = CollectionProgress.CountPriorities(_catalog.UniqueItems, _collection);
        _summary.Text = _collection.LoadError == null ? Loc.F("Farm.PrioritySummary", count.Total - count.Owned, count.Total) : Loc.T("Farm.CollectionUnavailable");
        _ready = false;
        try
        {
            var choices = FarmObjectiveCatalog.Objectives(_catalog, _collection, French, _includeOwned.IsChecked == true)
                .Select(r => new Choice(r.Item.Id, (_collection.IsOwned(r.Item.Id) ? "✓ " : "★ ") + Label(r))).ToArray();
            Fill(_goals, choices, selected);
            if (_goals.SelectedItem is { } goal) _goals.ScrollIntoView(goal);
        }
        finally { _ready = true; }
        RenderSources();
    }
    private void UpdateActions()
    {
        bool writable = _collection.LoadError == null;
        _add.IsEnabled = writable && Key(_picker) is { } id && !_collection.IsPriority(id);
        _remove.IsEnabled = _owned.IsEnabled = writable && SelectedId != null;
        _owned.IsChecked = SelectedId is { } selected && _collection.IsOwned(selected);
    }
    private bool Change(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
        {
            UpdateActions();
            MessageBox.Show(Loc.T("Farm.CollectionWriteError") + "\n" + ex.GetBaseException().Message, Loc.T("Farm.GoalsTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }
    private void RenderSources()
    {
        _note.Text = Loc.T(_bestRate.IsChecked == true ? "Farm.GoalsRateNoteBest" : "Farm.GoalsRateNote");
        _itemHeading.Children.Clear(); _rows.Children.Clear();
        var id = SelectedId;
        var representative = id == null ? null : _catalog.Rows.FirstOrDefault(r => r.Item.Id == id);
        VisibleSources = id == null ? Array.Empty<DropTableRow>() : FarmObjectiveCatalog.Sources(_catalog, id, Key(_section), _bestRate.IsChecked == true);
        UpdateActions();
        if (representative == null)
        {
            _selection.Text = Loc.T("Farm.GoalsEmpty"); _sourceCount.Text = ""; _headers.Visibility = Visibility.Collapsed; return;
        }
        _headers.Visibility = Visibility.Visible;
        _itemHeading.Children.Add(DropLink.Text(representative.ItemName(French), "#63D8F0", () => ItemRequested?.Invoke(representative.Reference), bold: true, size: 18));
        _selection.Text = representative.Item.Id + (_collection.IsOwned(id!) ? " · ✓ " + Loc.T("Farm.Owned") : "");
        _sourceCount.Text = Loc.F("Drops.FilteredCount", VisibleSources.Length, FarmObjectiveCatalog.Sources(_catalog, id!).Length);
        if (VisibleSources.Length == 0 && Key(_section) is { Length: > 0 } section)
        {
            _headers.Visibility = Visibility.Collapsed;
            _rows.Children.Add(DropLink.Text(Loc.F("Farm.NoSectionSources", representative.ItemName(French), section), "#EBC886"));
            var clear = ActionButton();
            clear.Content = Loc.T("Farm.AllSections");
            clear.HorizontalAlignment = HorizontalAlignment.Left;
            clear.Click += (_, _) => _section.SelectedIndex = 0;
            _rows.Children.Add(clear);
        }
        else if (VisibleSources.Length == 0)
            _rows.Children.Add(DropLink.Text(Loc.T("Drops.NoMatches"), "#9CB5CB"));
        foreach (var group in VisibleSources.GroupBy(r => FarmObjectiveCatalog.RateGroup(r.Reference)))
        {
            var heading = DropLink.Text(Loc.T("Farm.GoalsRateGroup." + group.Key), group.Key == 0 ? "#63D8F0" : "#EBC886", bold: true, size: 12);
            _rows.Children.Add(new Border { Background = DropLink.BrushOf("#20394A"), Padding = new Thickness(7, 5, 7, 5), Margin = new Thickness(0, 5, 0, 3), Child = heading });
            foreach (var row in group)
            {
                var r = row.Reference;
                var line = new Grid();
                DefineColumns(line);
                var context = new StackPanel();
                context.Children.Add(DropLink.Text(Loc.T("Drops.Episode") + " " + r.Episode + " · " + FarmObjectiveCatalog.ZoneName(row.Zone), "#D9E7F5", size: 12));
                context.Children.Add(DropLink.Text(Loc.T("Drops.Difficulty." + r.Difficulty), DropPresentation.DifficultyColor(r.Difficulty), size: 11));
                AddCell(line, context, 0);
                AddCell(line, DropLink.Text(r.Source, r.IsEnemySource ? "#63D8F0" : "#D9E7F5", r.IsEnemySource ? () => EnemyRequested?.Invoke(r) : null, size: 12), 1);
                AddCell(line, SectionIdIcon.Badge(r.SectionId, 15), 2);
                var rates = new StackPanel(); rates.Children.Add(DropLink.Text(r.DisplayRate, "#EBC886", size: 12));
                if (r.IsAcquisitionUnconfirmed) rates.Children.Add(DropLink.Text(Loc.T("Farm.Unconfirmed"), "#EBC886", size: 11));
                AddCell(line, rates, 3);
                _rows.Children.Add(new Border { Child = line, BorderBrush = DropLink.BrushOf("#304B63"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(3, 5, 3, 5) });
            }
        }
        _scroll.ScrollToTop();
    }
    private static void DefineColumns(Grid row)
    {
        foreach (double width in new[] { 1.25, 1.15, 0.8, 0.85 }) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
    }
    private static void AddCell(Grid row, FrameworkElement child, int column)
    {
        child.Margin = new Thickness(3, 0, 4, 0); child.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(child, column); row.Children.Add(child);
    }
}
