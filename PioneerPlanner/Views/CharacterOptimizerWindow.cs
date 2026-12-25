using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal sealed class OptimizerView : UserControl
{
    private sealed record RareChoice(int Id, string Name);
    private readonly CheckBox _requireRare = new();
    private readonly ComboBox _rareForm = new() { MinHeight = 32, IsEnabled = false };
    private sealed record ModeOption(OptimizerMode Mode, string Label);
    private sealed record UnitChoice(string? Id, string Label);
    private sealed record SectionChoice(string Name, Brush ColorBrush);
    private readonly Expander _startingState = new() { IsExpanded = true };
    private readonly Expander _setupHelp = new() { IsExpanded = false };
    private readonly ScrollViewer _previewScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly SectionIdIcon _sectionIcon = new() { Width = 22, Height = 22, Margin = new Thickness(0,0,8,0), VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _buildDetails = new() { Visibility = Visibility.Collapsed };
    private readonly TextBlock _plannedMaterials = Text("", 13);
    private readonly TextBlock _plannedMag = Text("", 13);
    private readonly TextBlock _plannedUnits = Text("", 13);
    private readonly Button _planMag = new() { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,2,0,5), Visibility = Visibility.Collapsed };
    private readonly CheckBox _routeTransfers = new() { IsChecked = true, Visibility = Visibility.Collapsed, Margin = new Thickness(0,0,0,4) };
    private (string ClassName, string SectionId, OptimizerMag Mag, int? Form)? _routeTarget;
    private readonly OptimizerComparison _comparison = new();
    private ComparedBuild? _lastBuild;
    internal string? HomeResult => _lastBuild is not { } entry ? null :
        snapshotHint.Visibility == Visibility.Visible ? Loc.T("Home.Stale") :
        Loc.F("Home.BuildResult", entry.Constraints.Request.Profile.ClassName, entry.Constraints.Request.TargetLevel,
            entry.Build.Capped, entry.Build.AvailableCaps);
    private readonly Button _attachBuild = new() { Margin = new Thickness(5,4,0,5) };
    private readonly Button _addComparison = new() { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,4,0,5) };
    private readonly Button _compare = new() { IsEnabled = false, Margin = new Thickness(0,0,8,0) };
    private bool _showingResult;
    private readonly ComboBox _mode = new();
    private readonly ComboBox[] _slots = Enumerable.Range(0, 4).Select(_ => new ComboBox()).ToArray();
    private readonly CheckBox _keepMag = new();
    private readonly TextBlock _magPlan = Text("", 12, "#8CA4BC");
    private readonly TextBlock _budget = Text("", 14, "#63D8F0", true);
    private readonly Grid _projection = new();
    private readonly Expander _milestones = new() { Visibility = Visibility.Collapsed, IsExpanded = false };
    private readonly TextBlock _milestoneText = Text("", 12, "#EAF4FF");
    private readonly TextBlock _pending = Text("", 12, "#ADC5DA");
    private readonly TextBlock _reserveHint = Text("", 12, "#9CB5CB");
    private readonly Button _optimize = new() { MinWidth = 120, IsEnabled = false };
    private readonly System.Windows.Controls.Primitives.UniformGrid _summary = new() { Columns=3, Margin=new Thickness(0,4,0,4) };
    private readonly TextBlock _result = Text("", 18, "#63D8F0",true);
    private readonly TextBlock _reserve = Text("", 18, "#65E0B1",true);
    private readonly TextBlock _free = Text("", 18, "#EAF4FF",true);
    private readonly TextBlock _candidates = Text("", 12, "#ADC5DA");
    private readonly ScrollViewer _setupScroll = new();
    private readonly TextBlock _projectionTitle = Text("", 16, "#EAF4FF", true);
    private readonly CheckBox[] _priorities = OptimizerSearch.Stats.Select(x => new CheckBox { Content = x, Foreground = Paint("#EAF4FF"), Margin = new Thickness(0,0,10,4) }).ToArray();
    private CancellationTokenSource? _search;
    private bool _closed;
    private StackPanel? _setupPanel;
    private readonly List<UnitChoice> _unitChoices = new();
    private readonly IReadOnlyDictionary<string, OptimizerUnit> _catalog;
    private readonly TextBlock _slotSummary = Text("", 12, "#8CA4BC");
    private readonly JsonElement _classes;
    private OptimizerConstraints? _constraints;
    private sealed record SourceOption(string Label, OptimizerProfile? Profile);
    private readonly ComboBox _source = new();
    private readonly ComboBox _class = new();
    private readonly ComboBox _section = new();
    private readonly TextBox _current = new() { Text = "1", MaxLength = 3 };
    private readonly TextBox _target = new() { Text = "200", MaxLength = 3 };
    private readonly CheckBox _shortTerm = new() { IsChecked = false };
    private readonly TextBlock _targetLabel = Text("", 13, "#8CA4BC");
    private readonly TextBlock _horizonHint = Text("", 12, "#8CA4BC");
    private readonly StackPanel _viewLevelPanel = new() { Visibility = Visibility.Collapsed };
    private readonly Slider _viewLevel = new() { Minimum = 1, Maximum = 200, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 10 };
    private readonly TextBlock _viewLevelLabel = Text("", 14, "#63D8F0", true);
    private readonly TextBlock _futureWarning = Text("", 12, "#F3D54E");
    private int _requestedViewLevel = 200;
    private readonly TextBlock _identity = Text("", 18, "#63D8F0");
    private readonly TextBlock _materials = Text("", 14);
    private readonly TextBlock _mag = Text("", 14);
    private readonly TextBlock _units = Text("", 14);
    private readonly TextBlock _status = Text("", 13);
    private bool _updating;
    private OptimizerRequest? _request;

    private readonly MainWindow shell;
    private readonly ToolSession session;
    private readonly TextBlock snapshotHint = Text("", 13, "#FFC43D");
    private bool syncing;
    internal void Stop() { _closed = true; _search?.Cancel(); }

    private static SourceOption Option(OptimizerProfile profile) =>
        new(Loc.F("L045", profile.Name, profile.ClassName, profile.SectionId, profile.Level), profile);

    // Updating the roster must never run ApplySource on an active configuration.
    // Keep an explicitly labelled snapshot if the backing character changed.
    internal void SyncProfiles(IEnumerable<Character> characters, OptimizerProfile? requested = null)
    {
        var selected = requested ?? (_source.SelectedItem as SourceOption)?.Profile;
        var options = new List<SourceOption> { new(Loc.T("Optimizer.Manual"), null) };
        options.AddRange(characters.Select(OptimizerSetup.FromCharacter).Select(Option));
        var match = selected == null ? options[0] :
            options.FirstOrDefault(o => o.Profile != null && OptimizerComparison.SameProfile(selected, o.Profile));
        if (requested != null && match == null) throw new InvalidOperationException(Loc.T("Save.Conflict"));
        var stale = match == null;
        if (match == null)
        {
            match = new SourceOption(Loc.F("Nav.Snapshot", Option(selected!).Label), selected);
            options.Add(match);
        }
        syncing = true;
        try
        {
            _source.ItemsSource = options;
            _source.SelectedItem = match;
            snapshotHint.Visibility = stale ? Visibility.Visible : Visibility.Collapsed;
            UpdateComparison();
        }
        finally { syncing = false; }
    }

    internal OptimizerView(MainWindow shell, ToolSession session, IEnumerable<Character> characters)
    {
        this.shell = shell;
        this.session = session;
        FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
        Background = Paint("#0B1220"); Foreground = Paint("#EAF4FF");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "characters.json")));
            _classes = doc.RootElement.GetProperty("classes").Clone();
        }
        catch { _classes = default; }
        _unitChoices.Add(new(null, Loc.T("Optimizer.AutoSlot")));
        _unitChoices.Add(new("", Loc.T("Optimizer.FreeSlot")));
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "items_catalog.json")));
            _catalog = OptimizerUnits.Load(doc.RootElement.GetProperty("items"), Loc.Language);
            foreach (var unit in _catalog.Values.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                _unitChoices.Add(new(unit.Id, unit.Name));
        }
        catch { _catalog = new Dictionary<string, OptimizerUnit>(); }
        foreach (var unit in new[] { new UnitChoice(OptimizerMaterials.GodAbility, "God/Ability"), new UnitChoice(OptimizerMaterials.GodBattle, "God/Battle") })
            if (!_unitChoices.Any(x => x.Id == unit.Id)) _unitChoices.Add(unit);
        var root = new DockPanel { Margin = new Thickness(18,12,18,10) };
        Content = root;
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };
        header.Children.Add(Text(Loc.T("Optimizer.Title"), 26, "#E1ECF7", true));
        header.Children.Add(Text(Loc.T("Optimizer.Subtitle"), 14, "#8CA4BC"));
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        var footer = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = true };
        _optimize.Content = Loc.T("Optimizer.Run");
        ActionIcon.Apply(_optimize, "IconRun", "PioneerPrimary");
        _optimize.Click += async (_, _) => await OptimizeAsync();
        DockPanel.SetDock(_optimize, Dock.Right); footer.Children.Add(_optimize);
        _compare.Click += (_, _) => { new OptimizerComparisonWindow(_comparison, _catalog, _classes, _lastBuild != null ? (int)_viewLevel.Value : (int?)null) { Owner = shell }.ShowDialog(); UpdateComparison(); };
        DockPanel.SetDock(_compare, Dock.Right); footer.Children.Add(_compare);
        UpdateComparison();
        footer.Children.Add(_status); DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Star) });
        root.Children.Add(grid);
        var setup = new StackPanel(); _setupPanel = setup; var preview = new StackPanel();
        _setupScroll.Content = Card(setup);
        _setupScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _setupScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        grid.Children.Add(_setupScroll);
        _previewScroll.Content = Card(preview); Grid.SetColumn(_previewScroll, 2); grid.Children.Add(_previewScroll);
        setup.Children.Add(Text(Loc.T("Optimizer.Setup"), 20, "#EAF4FF", true));
        AddField(setup, "Optimizer.Source", _source);
        snapshotHint.Text = Loc.T("Nav.Stale");
        setup.Children.Add(snapshotHint);
        ContextHelp.Attach(_source, "Help.Optimizer.Source");
        var identityGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        var classGroup = new StackPanel { Margin = new Thickness(0,0,8,0) };
        var sectionGroup = new StackPanel();
        AddField(classGroup, "L024", _class); AddField(sectionGroup, "Optimizer.Section", _section);
        identityGrid.Children.Add(classGroup); identityGrid.Children.Add(sectionGroup); setup.Children.Add(identityGrid);
        var levelGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        var currentGroup = new StackPanel { Margin = new Thickness(0,0,8,0) };
        var targetGroup = new StackPanel();
        AddField(currentGroup, "Optimizer.CurrentLevel", _current);
        targetGroup.Children.Add(_targetLabel);
        CompactField(_target); targetGroup.Children.Add(_target);
        _targetLabel.Text = Loc.T("Optimizer.ViewLevel");
        levelGrid.Children.Add(currentGroup); levelGrid.Children.Add(targetGroup); setup.Children.Add(levelGrid);
        _shortTerm.Content = Loc.T("Optimizer.ShortTerm"); _shortTerm.Foreground = Paint("#EAF4FF");
        setup.Children.Add(_shortTerm); setup.Children.Add(_horizonHint);
        ContextHelp.Attach(_shortTerm, "Help.Optimizer.Horizon");
        ContextHelp.Attach(_target, "Help.Optimizer.Horizon");
        ContextHelp.Attach(_targetLabel, "Help.Optimizer.Horizon");
        _shortTerm.Checked += (_, _) => Refresh(); _shortTerm.Unchecked += (_, _) => Refresh();
        AddField(setup, "Optimizer.Mode", _mode);
        _mode.ItemsSource = Enum.GetValues<OptimizerMode>().Select(m => new ModeOption(m, Loc.T("Optimizer.Mode." + m))).ToArray();
        _mode.DisplayMemberPath = nameof(ModeOption.Label);
        ContextHelp.Attach(_mode, "Help.Optimizer.Mode");
        setup.Children.Add(Text(Loc.T("Optimizer.ProfileResetHint"), 12, "#8CA4BC"));
        var slotGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        for (int i = 0; i < 4; i++)
        {
            var stack = new StackPanel { Margin = new Thickness(0, 0, i % 2 == 0 ? 8 : 0, 0) };
            stack.Children.Add(Text(Loc.T("L083") + (i + 1), 12));
            _slots[i].ItemsSource = _unitChoices;
            _slots[i].DisplayMemberPath = nameof(UnitChoice.Label);
            CompactField(_slots[i]);
            ContextHelp.Attach(_slots[i], "Help.Optimizer.Slot");
            stack.Children.Add(_slots[i]); slotGrid.Children.Add(stack);
            _slots[i].SelectionChanged += (_, _) => Refresh();
        }
        setup.Children.Add(slotGrid);
        setup.Children.Add(_slotSummary);
        _keepMag.Content = Loc.T("Optimizer.KeepMag"); _keepMag.Foreground = Paint("#EAF4FF");
        _keepMag.Margin = new Thickness(0, 4, 0, 0); setup.Children.Add(_keepMag);
        ContextHelp.Attach(_keepMag, "Help.Optimizer.KeepMag");
        var rareRow = new Grid { Margin = new Thickness(0,3,0,0) };
        rareRow.ColumnDefinitions.Add(new ColumnDefinition()); rareRow.ColumnDefinitions.Add(new ColumnDefinition());
        _requireRare.Content = Loc.T("Optimizer.RequireRare"); _requireRare.Foreground = Paint("#EAF4FF");
        _requireRare.VerticalAlignment = VerticalAlignment.Center;
        CompactField(_rareForm);
        _rareForm.ItemsSource = new[] { "Deva", "Rati", "Savitri", "Rukmin", "Pushan", "Diwari", "Sato", "Bhima", "Nidra" }
            .Select((name, i) => new RareChoice(GameConstants.FirstRareForm + i, name)).OrderBy(x => x.Name).ToArray();
        _rareForm.DisplayMemberPath = nameof(RareChoice.Name);
        _rareForm.SelectedItem = ((IEnumerable<RareChoice>)_rareForm.ItemsSource).First(x => x.Name == "Sato");
        rareRow.Children.Add(_requireRare); Grid.SetColumn(_rareForm, 1); rareRow.Children.Add(_rareForm); setup.Children.Add(rareRow);
        ContextHelp.Attach(_requireRare, "Help.Optimizer.Rare");
        ContextHelp.Attach(_rareForm, "Help.Optimizer.Rare");
        setup.Children.Add(_magPlan);
        var prioritiesLabel = Text(Loc.T("Optimizer.Priorities"), 13, "#8CA4BC");
        ContextHelp.Attach(prioritiesLabel, "Help.Optimizer.Priority");
        setup.Children.Add(prioritiesLabel);
        var prioritiesPanel = new WrapPanel();
        foreach (var check in _priorities)
        {
            ContextHelp.Attach(check, "Help.Optimizer.Priority");
            prioritiesPanel.Children.Add(check);
            check.Checked += (_, _) => Refresh(); check.Unchecked += (_, _) => Refresh();
        }
        setup.Children.Add(prioritiesPanel);
        var setupActions = new WrapPanel { Margin = new Thickness(0,4,0,0) };
        var openBuild = new Button { Content = Loc.T("BuildFiles.Open"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,0,6,4), Padding = new Thickness(12,6,12,6) };
        ActionIcon.Apply(openBuild, "IconOpen");
        openBuild.Click += (_, _) =>
        {
            if (_search != null) return;
            var entry = OptimizerBuildDialogs.Open(shell,_classes,_catalog);
            if (entry == null) return;
            var outcome = _comparison.Add(entry);
            _status.Text = Loc.T("Compare." + outcome); UpdateComparison();
            if (outcome == ComparisonAdd.Added || outcome == ComparisonAdd.Duplicate)
            {
                new OptimizerComparisonWindow(_comparison,_catalog,_classes) { Owner=shell }.ShowDialog(); UpdateComparison();
            }
            else MessageBox.Show(shell,Loc.T("Compare." + outcome));
        };
        setupActions.Children.Add(openBuild);
        var diagnostics = new Button { Content = Loc.T("Diagnostics.Title"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,0,6,4), Padding = new Thickness(12,6,12,6) };
        diagnostics.Click += (_,_) => DiagnosticsWindow.Open(shell, "optimizer");
        setupActions.Children.Add(diagnostics);
        setup.Children.Add(setupActions);
        // Explanations stay available without taking up form space by default.
        _setupHelp.Header = Loc.T("Optimizer.SetupHelp");
        _setupHelp.Foreground = Paint("#9CB5CB");
        _setupHelp.Margin = new Thickness(0,4,0,0);
        var help = new StackPanel { Margin = new Thickness(8,3,0,0) };
        help.Children.Add(Text(Loc.T("Optimizer.ReadOnly"), 12, "#8CA4BC"));
        help.Children.Add(Text(Loc.T("Optimizer.SlotHint"), 12, "#8CA4BC"));
        _setupHelp.Content = help;
        setup.Children.Add(_setupHelp);
        _keepMag.Checked += (_, _) => { _requireRare.IsChecked = false; _requireRare.IsEnabled = false; Refresh(); };
        _keepMag.Unchecked += (_, _) => { _requireRare.IsEnabled = true; Refresh(); };
        _requireRare.Checked += (_, _) => { _rareForm.IsEnabled = true; Refresh(); };
        _requireRare.Unchecked += (_, _) => { _rareForm.IsEnabled = false; Refresh(); };
        _rareForm.SelectionChanged += (_, _) => Refresh();
        _mode.SelectionChanged += (_, _) => ApplyMode();
        _mode.SelectedIndex = 0;
        _projectionTitle.FontSize = 20;
        preview.Children.Add(_projectionTitle);
        var identityRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,0,0,4) };
        identityRow.Children.Add(_sectionIcon); identityRow.Children.Add(_identity); preview.Children.Add(identityRow);
        void Metric(string key,TextBlock value)
        {
            var body = new StackPanel();
            body.Children.Add(Text(Loc.T(key),12,"#BDD0E1"));
            body.Children.Add(value);
            _summary.Children.Add(new Border { Background=Paint("#20394D"), CornerRadius=new CornerRadius(7),
                Padding=new Thickness(9,5,9,5), Margin=new Thickness(0,0,5,0), Child=body });
        }
        Metric("Sheet.Caps",_result);
        Metric("Sheet.Reserve",_reserve);
        Metric("Sheet.Free",_free);
        preview.Children.Add(_summary);
        _addComparison.Content = Loc.T("Compare.Add");
        ContextHelp.Attach(_addComparison, "Help.Optimizer.Compare");
        _addComparison.Click += (_, _) =>
        {
            if (_search != null || _lastBuild is null) return;
            var outcome = _comparison.Add(_lastBuild);
            _status.Text = Loc.T("Compare." + outcome);
            UpdateComparison();
        };
        var buildActions = new WrapPanel();
        buildActions.Children.Add(_addComparison);
        foreach (bool report in new[] { false, true })
        {
            var button = new Button { Content = Loc.T(report ? "BuildFiles.Export" : "BuildFiles.Save"), Margin = new Thickness(5,4,0,5) };
            ActionIcon.Apply(button, report ? "IconExport" : "IconSave");
            button.Click += (_, _) => { if (_search == null && _lastBuild is ComparedBuild entry) OptimizerBuildDialogs.Save(shell,entry,report,_classes,_catalog); };
            buildActions.Children.Add(button);
        }
        _attachBuild.Content = Loc.T("TargetBuild.Attach");
        _attachBuild.ToolTip = Loc.T("TargetBuild.AttachHint");
        _attachBuild.Click += (_, _) => { if (_search == null && _lastBuild is ComparedBuild entry) OptimizerBuildDialogs.Attach(shell, entry); };
        buildActions.Children.Add(_attachBuild);
        _buildDetails.Children.Add(buildActions);
        AddPreview(_buildDetails, "Optimizer.AdditionalTitle", _plannedMaterials);
        AddPreview(_buildDetails, "L077", _plannedMag);
        _planMag.Content = Loc.T("Optimizer.PlanMag");
        _planMag.ToolTip = Loc.T("Optimizer.PlanMagHint");
        _planMag.Click += (_, _) => OpenMagRoute();
        _routeTransfers.Content = Loc.T("Mag.AllowTransfers");
        _routeTransfers.Foreground = Paint("#EAF4FF");
        ContextHelp.Attach(_routeTransfers, "Mag.TemporarilyTransferTheMagToAnotherCharacter");
        _buildDetails.Children.Add(_routeTransfers);
        _buildDetails.Children.Add(_planMag);
        AddPreview(_buildDetails, "Optimizer.BuildUnits", _plannedUnits);
        preview.Children.Add(_buildDetails);
        preview.Children.Add(Text(Loc.T("Optimizer.BudgetTitle"), 15, "#EAF4FF", true));
        preview.Children.Add(_budget);
        ContextHelp.Attach(_budget, "Help.Optimizer.Budget");
        _reserveHint.Visibility = Visibility.Collapsed;
        preview.Children.Add(_reserveHint);
        _viewLevelPanel.Children.Add(_viewLevelLabel);
        _viewLevelPanel.Children.Add(_viewLevel);
        ContextHelp.Attach(_viewLevel, "Help.Optimizer.Projection");
        _viewLevelPanel.Children.Add(Text(Loc.T("Optimizer.ViewHint"), 12, "#ADC5DA"));
        _viewLevelPanel.Children.Add(_futureWarning);
        preview.Children.Add(_viewLevelPanel);
        _viewLevel.ValueChanged += (_, _) => { if (_lastBuild != null) RenderViewedBuild(); };
        preview.Children.Add(_projection);
        var notes = Text(Loc.T("Character.MaxHpTpInfo"), 12, "#ADC5DA");
        _milestones.Header = Loc.T("Optimizer.Milestones");
        _milestones.Foreground = Paint("#9CB5CB");
        _milestones.Margin = new Thickness(0, 7, 0, 4);
        var progression = new StackPanel { Margin = new Thickness(8, 4, 0, 2) };
        progression.Children.Add(Text(Loc.T("Optimizer.MilestoneHint"), 12, "#ADC5DA"));
        progression.Children.Add(_milestoneText);
        progression.Children.Add(_candidates);
        _milestones.Content = progression;
        preview.Children.Add(_milestones);
        _pending.Text = Loc.T("Optimizer.Pending"); preview.Children.Add(_pending);
        preview.Children.Add(new Expander { Header = Loc.T("Display.Limits"), Content = notes, Margin = new Thickness(0,5,0,0) });
        // Keep the original snapshot accessible without using result space.
        _startingState.Header = Loc.T("Optimizer.Profile");
        _startingState.Foreground = Paint("#9CB5CB");
        _startingState.Margin = new Thickness(0,8,0,0);
        var snapshot = new StackPanel { Margin = new Thickness(8,4,0,0) };
        AddPreview(snapshot, "L062", _materials);
        AddPreview(snapshot, "L077", _mag);
        AddPreview(snapshot, "Optimizer.SavedUnits", _units);
        snapshot.Children.Add(Text(Loc.T("Optimizer.DraftHint"), 12, "#ADC5DA"));
        _startingState.Content = snapshot;
        preview.Children.Add(_startingState);
        _class.ItemsSource = GameConstants.Classes;
        _section.ItemsSource = GameConstants.Sections.Select(name => new SectionChoice(name, SectionIdIcon.ColorFor(name))).ToArray();
        _section.SelectedValuePath = nameof(SectionChoice.Name);
        TextSearch.SetTextPath(_section, nameof(SectionChoice.Name));
        var sectionTemplate = new DataTemplate(typeof(SectionChoice));
        var rowFactory = new FrameworkElementFactory(typeof(StackPanel));
        rowFactory.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        var iconFactory = new FrameworkElementFactory(typeof(SectionIdIcon));
        iconFactory.SetBinding(SectionIdIcon.SectionIdProperty, new Binding(nameof(SectionChoice.Name)));
        iconFactory.SetValue(FrameworkElement.WidthProperty, 20.0);
        iconFactory.SetValue(FrameworkElement.HeightProperty, 20.0);
        iconFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(0,0,7,0));
        rowFactory.AppendChild(iconFactory);
        var textFactory = new FrameworkElementFactory(typeof(TextBlock));
        textFactory.SetBinding(TextBlock.TextProperty, new Binding(nameof(SectionChoice.Name)));
        textFactory.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(SectionChoice.ColorBrush)));
        textFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        rowFactory.AppendChild(textFactory);
        sectionTemplate.VisualTree = rowFactory;
        _section.ItemTemplate = sectionTemplate;
        _source.DisplayMemberPath = nameof(SourceOption.Label);
        SyncProfiles(characters);
        NumericInput.Attach(_current); NumericInput.Attach(_target);
        _source.SelectionChanged += (_, _) =>
        {
            if (syncing) return;
            if (snapshotHint.Visibility == Visibility.Visible)
            {
                // A deliberate selection retires the old snapshot.
                SyncProfiles(shell.Roster);
            }
            ApplySource();
        };
        _class.SelectionChanged += (_, _) => Refresh();
        _section.SelectionChanged += (_, _) => Refresh();
        _current.TextChanged += (_, _) => Refresh();
        _target.TextChanged += (_, _) =>
        {
            if (_updating) return;
            if (_shortTerm.IsChecked != true && _lastBuild is ComparedBuild entry &&
                int.TryParse(_target.Text, out int level) && level >= entry.Constraints.Request.Profile.Level && level <= 200)
            {
                _requestedViewLevel = level;
                _viewLevel.Value = level;
                return;
            }
            Refresh();
        };
        ApplySource();
    }

    // A deliberate handoff from the sheet. No search, save or attachment on navigation.
    internal void Prepare(IEnumerable<Character> roster,Character saved,ComparedBuild? goal)
    {
        var next = CharacterBuildPlan.Prepare(OptimizerSetup.FromCharacter(saved),goal);
        if (next.UnitSlots.Any(id => !_unitChoices.Any(x => x.Id == id)))
            throw new InvalidOperationException(Loc.T("TargetBuild.Invalid"));
        SyncProfiles(roster,next.Request.Profile);
        ApplySource(next,goal);
        _setupScroll.ScrollToTop();
        _previewScroll.ScrollToTop();
    }

    private void ApplySource(OptimizerConstraints? prepared = null, ComparedBuild? goal = null)
    {
        _updating = true;
        try
        {
            var profile = (_source.SelectedItem as SourceOption)?.Profile;
            _class.SelectedItem = profile?.ClassName ?? GameConstants.Classes[0];
            _section.SelectedValue = profile?.SectionId ?? GameConstants.Sections[0];
            _current.Text = (profile?.Level ?? 1).ToString();
            if (!int.TryParse(_target.Text, out int target) || target < (profile?.Level ?? 1)) _target.Text = "200";
            _class.IsEnabled = _section.IsEnabled = _current.IsEnabled = profile is null;
            _keepMag.IsChecked = false;
            _requireRare.IsChecked = false;
            foreach (var check in _priorities) check.IsChecked = false;
            _keepMag.IsEnabled = profile is not null && (OptimizerMags.Level(OptimizerMags.Saved(profile)) > 0);
            if (prepared != null)
            {
                _shortTerm.IsChecked = prepared.Request.TargetLevel < 200;
                _target.Text = prepared.Request.TargetLevel.ToString();
                _mode.SelectedItem = _mode.Items.Cast<ModeOption>().Single(x => x.Mode == prepared.Mode);
                for (int i=0; i<4; i++) _slots[i].SelectedItem = _unitChoices.Single(x => x.Id == prepared.UnitSlots[i]);
                _keepMag.IsChecked = prepared.KeepMag;
                _rareForm.SelectedItem = _rareForm.Items.Cast<RareChoice>().Single(x =>
                    prepared.RequiredMagForm.HasValue ? x.Id == prepared.RequiredMagForm.Value : x.Name == "Sato");
                _requireRare.IsChecked = prepared.RequiredMagForm.HasValue;
                foreach (var check in _priorities) check.IsChecked = goal?.Priorities.Contains((string)check.Content) == true;
            }
        }
        finally { _updating = false; }
        Refresh();
    }

    private void ApplyMode()
    {
        if (_updating || _mode.SelectedItem is not ModeOption option) return;
        _updating = true;
        try
        {
            foreach (var check in _priorities) check.IsChecked = false;
            var defaults = OptimizerMaterials.DefaultSlots(option.Mode);
            for (int i = 0; i < 4; i++) _slots[i].SelectedItem = _unitChoices.First(x => x.Id == defaults[i]);
        }
        finally { _updating = false; }
        Refresh();
    }

    private void Refresh()
    {
        if (_updating || _source.SelectedItem is not SourceOption source) return;
        _optimize.IsEnabled = false;
        _lastBuild = null; _addComparison.Visibility = Visibility.Collapsed;
        _viewLevelPanel.Visibility = Visibility.Collapsed;
        _futureWarning.Text = "";
        bool shortTerm = _shortTerm.IsChecked == true;
        _targetLabel.Text = Loc.T(shortTerm ? "Optimizer.TargetLevel" : "Optimizer.ViewLevel");
        _horizonHint.Text = Loc.T(shortTerm ? "Optimizer.ShortHint" : "Optimizer.LongHint");
        _horizonHint.Foreground = Paint(shortTerm ? "#F3D54E" : "#8CA4BC");
        _result.Text = "";
        _milestones.Visibility = Visibility.Collapsed;
        _milestones.IsExpanded = false;
        _reserveHint.Visibility = Visibility.Collapsed;
        _summary.Visibility = Visibility.Collapsed;
        _buildDetails.Visibility = Visibility.Collapsed;
        _routeTarget = null;
        _pending.Text = Loc.T("Optimizer.Pending");
        _planMag.Visibility = Visibility.Collapsed;
        _routeTransfers.Visibility = Visibility.Collapsed;
        if (_showingResult) { _startingState.IsExpanded = true; _previewScroll.ScrollToTop(); }
        _showingResult = false;
        _projectionTitle.Text = Loc.T("Optimizer.ProjectionTitle");
        var profile = source.Profile ?? OptimizerSetup.Manual(
            _class.SelectedItem as string ?? "", _section.SelectedValue as string ?? "",
            int.TryParse(_current.Text, out int current) ? current : 0);
        int target = int.TryParse(_target.Text, out int parsed) ? parsed : 0;
        var request = new OptimizerRequest(profile, target);
        var error = OptimizerSetup.Validate(request);
        _request = error == OptimizerInputError.None ? OptimizerProgression.SearchRequest(request, shortTerm) : null;
        _requestedViewLevel = target;
        _identity.Text = Loc.F("Optimizer.Identity", profile.ClassName, profile.SectionId, profile.Level);
        _identity.Foreground = SectionIdIcon.ColorFor(profile.SectionId);
        _sectionIcon.SectionId = profile.SectionId;
        _startingState.Header = Loc.T("Optimizer.Profile") + " — " + Loc.F("Optimizer.Identity", profile.ClassName, profile.SectionId, profile.Level);
        _materials.Text = Loc.F("Optimizer.MaterialValues", profile.PowerMaterials, profile.DefenseMaterials,
            profile.MindMaterials, profile.EvadeMaterials, profile.LuckMaterials, profile.HpMaterials, profile.TpMaterials);
        SetMagText(_mag, profile.MagDef, profile.MagPow, profile.MagDex, profile.MagMind);
        var equipped = profile.UnitIds.Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => _unitChoices.FirstOrDefault(x => x.Id == id)?.Label ?? id).ToArray();
        _units.Text = equipped.Length == 0 ? Loc.T("L064") : string.Join(" · ", equipped);
        _status.Text = _request != null ? Loc.F("Optimizer.Ready", _request.Profile.Level, _request.TargetLevel) : Loc.T("Optimizer.Error." + error);
        _status.Foreground = Paint(_request != null ? "#63D8F0" : "#FF9999");
        _constraints = null;
        _slotSummary.Text = "";
        _magPlan.Text = Loc.T("Optimizer.NewMagPending");
        _projection.Children.Clear(); _projection.RowDefinitions.Clear(); _projection.ColumnDefinitions.Clear();
        if (_request is null) { _budget.Text = ""; return; }
        var draft = new MaterialAllocation();
        if (!OptimizerMaterials.TryBudget(profile, draft, out var budget) || budget is null) { InvalidBudget(); return; }
        _budget.Foreground = Paint("#63D8F0");
        _budget.Text = Loc.F("Optimizer.BudgetValues", budget.CommonUsed, budget.CommonLimit, budget.CommonRemaining, budget.HpRemaining, budget.TpRemaining);
        if (_mode.SelectedItem is not ModeOption mode) return;
        var constraints = new OptimizerConstraints(_request, mode.Mode, draft, _keepMag.IsChecked == true,
            Array.AsReadOnly(_slots.Select(x => (x.SelectedItem as UnitChoice)?.Id).ToArray()),
            _requireRare.IsChecked == true ? (_rareForm.SelectedItem as RareChoice)?.Id : null);
        _slotSummary.Text = Loc.F("Optimizer.SlotSummary", constraints.UnitSlots.Count(x => !string.IsNullOrEmpty(x)), constraints.UnitSlots.Count(x => x == ""), constraints.UnitSlots.Count(x => x is null));
        if (_classes.ValueKind != JsonValueKind.Array) { ShowProjectionError(); return; }
        try
        {
            if (constraints.KeepMag && !OptimizerMags.IsValid(OptimizerMags.Saved(profile)))
            {
                _magPlan.Text = Loc.T("Optimizer.InvalidMag");
                ShowProjectionError(); return;
            }
            if (constraints.RequiredMagForm.HasValue) _magPlan.Text = Loc.T("Optimizer.RareScope");
            var mag = OptimizerMags.Resolve(constraints);
            if (mag != null)
                _magPlan.Text = Loc.F("Optimizer.LockedMag", mag.Def, mag.Pow, mag.Dex, mag.Mind, OptimizerMags.Level(mag));
            _projectionTitle.Text = Loc.F("Optimizer.BeforeAt", target);
            RenderProjection(OptimizerUnits.Project(constraints with { Request = request }, _classes, _catalog), profile.ClassName);
            _constraints = constraints;
            _optimize.IsEnabled = _search == null;
        }
        catch { ShowProjectionError(); }
    }
    private async Task OptimizeAsync()
    {
        if (_search != null) { _search.Cancel(); return; }
        if (_constraints is not OptimizerConstraints constraints) return;
        var selected = _priorities.Where(x => x.IsChecked == true).Select(x => (string)x.Content).ToArray();
        var cts = session.Begin(Calculation.Optimizer);
        if (cts == null) { _status.Text = Loc.T("Nav.Busy"); return; }
        _search = cts;
        try
        {
            if (_setupPanel != null) _setupPanel.IsEnabled = false;
            ActionIcon.Apply(_optimize, "IconStop", "PioneerDanger");
            _optimize.Content = Loc.T("Optimizer.CancelSearch");
            _planMag.IsEnabled = false; _addComparison.IsEnabled = false; _attachBuild.IsEnabled = false; _compare.IsEnabled = false;
            _status.Text = Loc.T("Optimizer.Searching");
            var build = await Task.Run(() => OptimizerSearch.Solve(constraints, _classes, _catalog, selected, cts.Token), cts.Token);
            if (_closed) return;
            cts.Token.ThrowIfCancellationRequested();
            var captured = OptimizerComparison.Capture(constraints, build, selected, _classes);
            _projection.Children.Clear(); _projection.RowDefinitions.Clear(); _projection.ColumnDefinitions.Clear();
            var a = build.Additional;
            var mag = build.Mag;
            var names = build.UnitSlots.Select(id => string.IsNullOrEmpty(id) ? Loc.T("Optimizer.FreeSlot") : _catalog[id].Name);
            _reserve.Text = captured.Budget.CommonRemaining.ToString();
            _free.Text = $"{build.UnitSlots.Count(string.IsNullOrEmpty)}/4";
            _candidates.Text = Loc.F("Sheet.Candidates",build.CandidatesChecked);
            _plannedMaterials.Text = Loc.F("Optimizer.MaterialValues", a.Power, a.Defense, a.Mind, a.Evade, a.Luck, a.HP, a.TP).Replace("\n", " · ");
            SetMagText(_plannedMag, mag.Def, mag.Pow, mag.Dex, mag.Mind, true);
            if (build.RequiredMagForm.HasValue)
            {
                var formName = ((IEnumerable<RareChoice>)_rareForm.ItemsSource).Single(x => x.Id == build.RequiredMagForm.Value).Name;
                _pending.Text = Loc.T("Optimizer.RareResultScope");
                _plannedMag.Inlines.InsertBefore(_plannedMag.Inlines.FirstInline!, new System.Windows.Documents.Run(formName + " · ") { Foreground = Paint("#63D8F0"), FontWeight = FontWeights.SemiBold });
            }
            _planMag.ToolTip = Loc.T(build.RequiredMagForm.HasValue ? "Optimizer.RareRouteHint" : "Optimizer.PlanMagHint");
            _routeTarget = OptimizerMags.CanPlanNew(constraints, mag)
                ? (constraints.Request.Profile.ClassName, constraints.Request.Profile.SectionId, mag, build.RequiredMagForm) : null;
            _planMag.Visibility = _routeTarget.HasValue ? Visibility.Visible : Visibility.Collapsed;
            _routeTransfers.Visibility = _routeTarget.HasValue && build.RequiredMagForm.HasValue ? Visibility.Visible : Visibility.Collapsed;
            _plannedUnits.Text = string.Join(" · ", names);
            _summary.Visibility = Visibility.Visible;
            _buildDetails.Visibility = Visibility.Visible;
            _startingState.IsExpanded = false;
            _showingResult = true;
            var profile = constraints.Request.Profile;
            _identity.Text = Loc.F("Optimizer.Identity", profile.ClassName, profile.SectionId, constraints.Request.TargetLevel);
            _previewScroll.ScrollToTop();
            if (OptimizerMaterials.TryBudget(constraints.Request.Profile, a, out var remaining) && remaining != null)
            {
                _budget.Text = Loc.F("Optimizer.ResultBudget", remaining.CommonUsed, remaining.CommonLimit, remaining.CommonRemaining, remaining.HpRemaining, remaining.TpRemaining);
                _reserveHint.Text = Loc.F("Optimizer.ReserveHint", remaining.CommonRemaining);
                _reserveHint.Visibility = remaining.CommonRemaining > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            _lastBuild = null; // suppress preview events while installing the new result
            _viewLevel.Minimum = profile.Level; _viewLevel.Maximum = 200;
            _viewLevel.Value = _requestedViewLevel;
            _viewLevelPanel.Visibility = Visibility.Visible;
            if (constraints.Request.TargetLevel < 200)
            {
                int redundant = OptimizerProgression.RedundantMaterialsAt200(constraints, build, _classes, _catalog);
                _futureWarning.Text = Loc.F("Optimizer.FutureWaste", redundant);
            }
            var milestones = captured.Milestones;
            string Level(int? n) => n.HasValue ? Loc.F("Optimizer.AtLevel", n.Value) : Loc.T("Optimizer.NotAtCap");
            _milestoneText.Text = string.Join("\n", milestones.Select(m => Loc.F("Optimizer.MilestoneRow", m.Stat, Level(m.WithUnits), Level(m.WithoutUnits))));
            _milestones.Visibility = Visibility.Visible;
            _lastBuild = captured; _addComparison.Visibility = Visibility.Visible;
            RenderViewedBuild();
            _status.Text = Loc.T("Optimizer.SearchDone");
            LocalDiagnostics.Record(() => LocalDiagnostics.Optimizer(constraints, selected, "success", build));
        }
        catch (OperationCanceledException) { LocalDiagnostics.Record(() => LocalDiagnostics.Optimizer(constraints, selected, "cancelled")); if (!_closed) _status.Text = Loc.T("Optimizer.SearchCancelled"); }
        catch (Exception ex) { LocalDiagnostics.Record(() => LocalDiagnostics.Optimizer(constraints, selected, "error", ex: ex)); if (!_closed) { _status.Text = Loc.T("L100") + ex.Message; _status.Foreground = Paint("#FF9999"); } }
        finally
        {
            _search = null; session.Finish(cts);
            if (!_closed)
            {
                if (_setupPanel != null) _setupPanel.IsEnabled = true;
                ActionIcon.Apply(_optimize, "IconRun", "PioneerPrimary");
                _optimize.Content = Loc.T("Optimizer.Run"); _optimize.IsEnabled = _constraints != null;
                _planMag.IsEnabled = _routeTarget.HasValue;
                UpdateComparison();
            }
        }
    }
    private void RenderViewedBuild()
    {
        if (_lastBuild is not ComparedBuild entry) return;
        int level = (int)_viewLevel.Value;
        var request = entry.Constraints.Request;
        var rows = OptimizerProgression.ProjectAtLevel(entry.Constraints, entry.Build, level, _classes, _catalog);
        _projectionTitle.Text = Loc.F("Sheet.Result",request.TargetLevel);
        _viewLevelLabel.Text = Loc.F("Optimizer.ViewAt", level, request.TargetLevel);
        if (_shortTerm.IsChecked != true)
        {
            _requestedViewLevel = level;
            _updating = true;
            try { _target.Text = level.ToString(); }
            finally { _updating = false; }
        }
        _identity.Text = Loc.F("Optimizer.Identity", request.Profile.ClassName, request.Profile.SectionId, level);
        int caps = rows.Count(r => r.Cap > 0 && r.Effective >= r.Cap.Value);
        _result.Text = $"{caps}/{entry.Build.AvailableCaps}";
        _result.Foreground = Paint(caps == entry.Build.AvailableCaps ? "#F3D54E" : "#63D8F0");
        if (level != request.TargetLevel)
            _viewLevelLabel.Text += Loc.F("Sheet.AtTarget",entry.Build.Capped,entry.Build.AvailableCaps);
        _projection.Children.Clear(); _projection.RowDefinitions.Clear(); _projection.ColumnDefinitions.Clear();
        RenderProjection(rows, request.Profile.ClassName);
    }
    private void UpdateComparison()
    {
        _compare.Content = Loc.F("Compare.Open", _comparison.Entries.Count, OptimizerComparison.Limit);
        _compare.IsEnabled = _search == null && _comparison.Entries.Count > 0;
        _addComparison.IsEnabled = _search == null && _lastBuild != null;
        _attachBuild.IsEnabled = _search == null && _lastBuild?.Constraints.Request.Profile.CharacterId != null && snapshotHint.Visibility != Visibility.Visible;
    }
    private void OpenMagRoute()
    {
        if (_search != null || _routeTarget is not { } target) return;
        try
        {
            var mag = target.Mag;
            shell.OpenRoute(shell,target.ClassName, target.SectionId, new[] { mag.Def, mag.Pow, mag.Dex, mag.Mind }, target.Form, _routeTransfers.IsChecked == true);
        }
        catch (Exception ex) { _status.Text = Loc.T("L100") + ex.Message; _status.Foreground = Paint("#FF9999"); }
    }
    private static void SetMagText(TextBlock block, int def, int pow, int dex, int mind, bool showLevel = false)
    {
        block.Inlines.Clear();
        int[] values = { def, pow, dex, mind };
        for(int i=0;i<values.Length;i++)
        {
            if(i>0) block.Inlines.Add(new System.Windows.Documents.Run(" · "));
            block.Inlines.Add(new System.Windows.Documents.Run($"{GameConstants.StatKeys[i]} {values[i]}") { Foreground=Paint(GameConstants.StatColors[i]), FontWeight=FontWeights.SemiBold });
        }
        if(showLevel) block.Inlines.Add(new System.Windows.Documents.Run($" ({values.Sum()}/200)"));
    }
    private void ShowProjectionError()
    {
        _projection.Children.Clear(); _projection.RowDefinitions.Clear(); _projection.ColumnDefinitions.Clear();
        _projection.Children.Add(Text(Loc.T("L067"), 13, "#FF9999"));
    }
    private void RenderProjection(IReadOnlyList<UnitProjection> rows, string className)
    {
        bool android = MaterialInference.IsAndroid(className);
        var vitalReferences = CharacterVitalReferences.ForClass(_classes, className);
        foreach (double width in new[] { 0.75, 1.0, 0.85, 0.85, 0.95, 1.15, 1.0, 0.95 })
            _projection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
        void Row(bool header, string[] cells, string color)
        {
            int r = _projection.RowDefinitions.Count;
            _projection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var stripe = new Border { Background = Paint(header ? "#20394D" : r % 2 == 0 ? "#192D40" : "#142234"), CornerRadius = new CornerRadius(4) };
            Grid.SetRow(stripe, r); Grid.SetColumnSpan(stripe, 8); _projection.Children.Add(stripe);
            for (int i=0; i<cells.Length; i++)
            {
                var t = Text(cells[i], 12, header ? "#9CB5CB" : i == 5 || i == 7 ? color : i == 6 ? (cells[6].EndsWith("*", StringComparison.Ordinal) ? "#9CB5CB" : "#F3D54E") : "#EAF4FF", header || i == 0 || i == 5);
                t.Margin = new Thickness(4, 2, 2, 2);
                Grid.SetRow(t, r); Grid.SetColumn(t, i); _projection.Children.Add(t);
            }
        }
        Row(true, new[] { "Stat", Loc.T("L070"), "Mat.", "Mag", Loc.T("L071"), Loc.T("L072"), Loc.T("Character.MaxReference"), Loc.T("Optimizer.Wasted") }, "#EAF4FF");
        foreach (var r in rows)
        {
            bool unavailable = android && (r.Stat == "MST" || r.Stat == "TP");
            string color = r.Excess > 0 ? "#FF9999" : r.Cap.HasValue && r.Effective == r.Cap.Value && !unavailable ? "#F3D54E" : "#63D8F0";
            int? reference = r.Stat == "HP" ? vitalReferences.HP : r.Stat == "TP" ? vitalReferences.TP : null;
            string target = r.Cap.HasValue ? r.Cap.Value.ToString() : reference.HasValue ? reference.Value.ToString() + "*" : "—";
            Row(false, new[] { r.Stat, r.Natural.ToString(), (r.ConsumedBonus + r.PlannedBonus).ToString("+0;-0;0"), r.MagBonus.ToString("+0.#;-0.#;0"), r.UnitBonus.ToString("+0.#;-0.#;0"), unavailable ? "—" : r.Effective.ToString("0.#"), unavailable ? "—" : target, r.Excess > 0 ? "+" + r.Excess.ToString("0.#") : "—" }, color);
        }
    }
    private void InvalidBudget()
    {
        _budget.Foreground = Paint("#FF9999"); _budget.Text = Loc.T("Optimizer.InvalidBudget");
        _status.Foreground = Paint("#FF9999"); _status.Text = _budget.Text;
    }

    private static SolidColorBrush Paint(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    private static TextBlock Text(string text, double size = 14, string color = "#EAF4FF", bool bold = false) => new()
    {
        Text = text, FontSize = size, Foreground = Paint(color), TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 1, 0, 2)
    };
    private static Border Card(UIElement content) => new()
    {
        Child = content, Background = Paint("#142234"), BorderBrush = Paint("#304B63"), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10), Padding = new Thickness(12), VerticalAlignment = VerticalAlignment.Top
    };
    private static void AddField(StackPanel panel, string key, Control field)
    {
        panel.Children.Add(Text(Loc.T(key), 13, "#8CA4BC"));
        CompactField(field);
        panel.Children.Add(field);
    }
    private static void CompactField(Control field)
    {
        field.MinHeight = 30; field.Margin = new Thickness(0, 0, 0, 2);
        if (field is TextBox input) input.Padding = new Thickness(9,3,9,3);
    }
    private static void AddPreview(StackPanel panel, string key, TextBlock value)
    {
        var block = new StackPanel { Margin = new Thickness(0, 0, 0, 3) };
        block.Children.Add(Text(Loc.T(key), 13, "#8CA4BC")); block.Children.Add(value);
        panel.Children.Add(block);
    }
}
