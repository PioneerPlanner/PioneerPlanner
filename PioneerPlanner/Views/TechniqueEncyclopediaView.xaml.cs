using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

public partial class TechniqueEncyclopediaView : UserControl
{
    private readonly TechniqueCatalog _catalog;
    private bool _ready;
    internal sealed record ListEntry(TechniqueDefinition Definition, string Subtitle)
    {
        public string Name => Definition.Name;
    }
    private static readonly TechniqueFamily[] Families = Enum.GetValues<TechniqueFamily>();
    private static readonly Brush TextColor = Brush("#D9E7F5"), Muted = Brush("#9CB5CB"),
        Accent = Brush("#63D8F0"), Green = Brush("#65E0B1"), Amber = Brush("#EBC886"),
        CellBg = Brush("#192C3D"), ActiveBg = Brush("#20465C");

    private readonly TechniqueGuide? _guide;
    internal event Action<string>? ItemRequested;
    internal TechniqueEncyclopediaView(TechniqueCatalog catalog, TechniqueGuide? guide = null)
    {
        _catalog = catalog;
        _guide = guide;
        InitializeComponent();
        IntegratedTabs.Apply(InfoTabs);
        InitSimulation();
        ReferenceSearchShortcut.Attach(this, SearchBox);
        RefreshLanguage();
    }

    private static Brush Brush(string hex)
    {
        var brush = (Brush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    private static string Family(TechniqueDefinition t) => Loc.T("Tech.Family." + t.Family);
    private static string Element(TechniqueDefinition t) => Loc.T("Tech.Element." + t.Element);
    private static string Describe(TechniqueDefinition t) => Loc.T("Tech.Desc." + t.Name);
    private string? SelectedClass => ClassFilter.SelectedIndex > 0 ? ClassFilter.SelectedItem as string : null;
    private TechniqueDefinition? Selected => (TechniqueList.SelectedItem as ListEntry)?.Definition;
    private int Episode => EpisodeFilter.SelectedIndex == 1 ? 2 : 1;
    private string Mode => ModeFilter.SelectedIndex == 1 ? "Normal" : "Solo";
    private int Target => Math.Max(0, LevelFilter.SelectedIndex);

    internal event Action<string>? ShopRequested;
    internal void NavigateToDisk(string id)
    {
        int family = FamilyFilter.SelectedIndex, playerClass = ClassFilter.SelectedIndex;
        int episode = EpisodeFilter.SelectedIndex, mode = ModeFilter.SelectedIndex, level = Target;
        int? technique = Selected?.Id;
        int range = LevelFilter.Items.Count - 1;
        string search = SearchBox.Text;
        bool? chances = ChanceToggle.IsChecked;
        int tab = InfoTabs.SelectedIndex;
        double offset = DetailScroll.VerticalOffset;
        LinkedSearch.Remember("Reference.DiskLink", () =>
        {
            _ready = false;
            FamilyFilter.SelectedIndex = family;
            ClassFilter.SelectedIndex = playerClass;
            EpisodeFilter.SelectedIndex = episode;
            ModeFilter.SelectedIndex = mode;
            ChanceToggle.IsChecked = chances;
            SearchBox.Text = search;
            // Empty searches have no selected disk to rebuild the previous range from.
            if (technique == null) FillLevels(range, level);
            InfoTabs.SelectedIndex = tab;
            RefreshList(technique, level);
            if (TechniqueList.SelectedItem is { } item) TechniqueList.ScrollIntoView(item);
            DetailScroll.ScrollToVerticalOffset(offset);
            FocusSearch();
        });
        _ready = false;
        FamilyFilter.SelectedIndex = ClassFilter.SelectedIndex = 0;
        InfoTabs.SelectedIndex = 0;
        SearchBox.Text = id;
        _ready = true;
        RefreshList();
    }
    private void Shop_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } technique) ShopRequested?.Invoke(technique.DiskId);
    }
    public void FocusSearch() => SearchBox.Focus();

    public void RefreshLanguage()
    {
        int f = Math.Max(0, FamilyFilter.SelectedIndex), c = Math.Max(0, ClassFilter.SelectedIndex);
        int e = Math.Max(0, EpisodeFilter.SelectedIndex), m = Math.Max(0, ModeFilter.SelectedIndex);
        int level = Target;
        _ready = false;
        try
        {
            SetChoices(FamilyFilter, Families.Select(x => Loc.T("Tech.Family." + x)).Prepend(Loc.T("Tech.AllFamilies")).ToArray(), f);
            SetChoices(ClassFilter, GameConstants.Classes.Prepend(Loc.T("Roster.AllClasses")).ToArray(), c);
            SetChoices(EpisodeFilter, new[] { Loc.T("Drops.Episode") + " I", Loc.T("Drops.Episode") + " II" }, e);
            SetChoices(ModeFilter, new[] { Loc.T("Enemies.Offline"), Loc.T("Enemies.Online") }, m);
            FillLevels(Selected?.MaxDiskLevel ?? 30, level);
        }
        finally { _ready = true; }
        RefreshList();
    }

    private void FillLevels(int maximum, int level) =>
        SetChoices(LevelFilter, Enumerable.Range(1, maximum)
            .Select(x => x.ToString(CultureInfo.CurrentCulture)).Prepend(Loc.T("Tech.AnyLevel")).ToArray(), level);

    private static void SetChoices(ComboBox box, string[] choices, int index)
    {
        box.ItemsSource = choices;
        box.SelectedIndex = index >= 0 && index < choices.Length ? index : 0;
    }

    private void Browse_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) RefreshList(); }
    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e) { if (_ready) RefreshList(); }
    private void Source_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) { RefreshSources(); if (sender == LevelFilter && Selected is { } t) RenderLevels(t); SyncSimulation(); } }
    private void Chance_Changed(object sender, RoutedEventArgs e) { if (_ready) RefreshSources(); }
    private void Technique_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) RefreshDetail(true); }
    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        LinkedSearch.Clear();
        InfoTabs.SelectedIndex = 0;
        _ready = false;
        try
        {
            SearchBox.Clear();
            FamilyFilter.SelectedIndex = ClassFilter.SelectedIndex = EpisodeFilter.SelectedIndex =
                ModeFilter.SelectedIndex = LevelFilter.SelectedIndex = 0;
            ChanceToggle.IsChecked = true;
        }
        finally { _ready = true; }
        RefreshList();
    }

    private void RefreshList(int? preferredId = null, int? preferredLevel = null)
    {
        int? previous = Selected?.Id;
        int familyIndex = FamilyFilter.SelectedIndex - 1;
        string query = SearchBox.Text.Trim();
        string? selectedClass = SelectedClass;
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        bool Match(string haystack) => compare.IndexOf(haystack, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        var rows = TechniqueCatalog.Definitions
            .Where(t => familyIndex < 0 || t.Family == Families[familyIndex])
            // Unknown compatibility never becomes an asserted prohibition.
            .Where(t => selectedClass == null || _catalog.MaxLevel(t.Id, selectedClass) != 0)
            .Where(t => query.Length == 0 || Match(t.Name) || Match(Family(t)) || Match(Element(t)) || Match(t.DiskId))
            .OrderBy(t => t.Family).ThenBy(t => t.Id)
            .Select(t => new ListEntry(t, selectedClass == null ? Family(t) :
                Family(t) + " · " + CapText(_catalog.MaxLevel(t.Id, selectedClass)))).ToArray();
        _ready = false;
        try
        {
            TechniqueList.ItemsSource = rows;
            TechniqueList.SelectedItem = rows.FirstOrDefault(x => x.Definition.Id == (preferredId ?? previous)) ?? rows.FirstOrDefault();
            CountLabel.Text = Loc.F("Tech.Count", rows.Length, TechniqueCatalog.Definitions.Count);
        }
        finally { _ready = true; }
        RefreshDetail(previous != Selected?.Id, preferredLevel);
    }

    private static string CapText(int? cap) => cap switch
    {
        null => Loc.T("Tech.Unknown"),
        0 => Loc.T("Tech.Forbidden"),
        _ => Loc.F("Tech.Level", cap.Value)
    };
    private static Brush ElementColor(TechniqueElement e) => e switch
    {
        TechniqueElement.Fire => Brush("#FF9684"),
        TechniqueElement.Ice => Brush("#93CBFF"),
        TechniqueElement.Lightning => Brush("#F3D57A"),
        TechniqueElement.Light => Brush("#FFF0BC"),
        TechniqueElement.Dark => Brush("#C0A2F5"),
        _ => Accent
    };

    private void RefreshDetail(bool scrollToTop, int? preferredLevel = null)
    {
        var t = Selected;
        Details.Visibility = t == null ? Visibility.Collapsed : Visibility.Visible;
        EmptyMessage.Visibility = t == null ? Visibility.Visible : Visibility.Collapsed;
        if (t == null) { Gear.Children.Clear(); Levels.Children.Clear(); CapsGrid.Children.Clear(); SourcesGrid.Children.Clear(); return; }
        int level = preferredLevel ?? Target;
        _ready = false;
        try
        {
            FillLevels(t.MaxDiskLevel, level);
        }
        finally { _ready = true; }
        DetailName.Text = t.Name;
        MagVisuals.ShowArt(GameArt,"Techniques",t.Id.ToString(),44);
        DetailName.Foreground = ElementColor(t.Element);
        DetailMeta.Text = Family(t) + (t.Element == TechniqueElement.None ? "" : " · " + Element(t)) +
            "  ·  " + Loc.F("Tech.MaxDisk", t.MaxDiskLevel);
        Description.Text = Describe(t);
        RenderGuide(t);
        SyncSimulation();
        CapsGrid.Children.Clear();
        foreach (string name in GameConstants.Classes)
        {
            int? cap = _catalog.MaxLevel(t.Id, name);
            bool active = name == SelectedClass;
            var content = new StackPanel();
            content.Children.Add(Label(name, TextColor, 12, true));
            content.Children.Add(Label(CapText(cap), cap == null ? Amber : cap == 0 ? Muted : Green, 12));
            CapsGrid.Children.Add(new Border
            {
                Background = active ? ActiveBg : CellBg, BorderBrush = active ? Accent : CellBg,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(6), Child = content
            });
        }
        RefreshSources();
        if (scrollToTop) DetailScroll.ScrollToTop();
    }

    private static TextBlock Label(string text, Brush color, double size, bool bold = false) => new()
    {
        Text = text, Foreground = color, FontSize = size, TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center
    };

    private void RefreshSources()
    {
        SourcesGrid.Children.Clear();
        SourcesGrid.RowDefinitions.Clear();
        SourcesGrid.ColumnDefinitions.Clear();
        var t = Selected;
        if (t == null) return;
        SourceContext.Text = $"{Loc.T("Drops.Episode")} {(Episode == 1 ? "I" : "II")}  ·  " +
            $"{Loc.T(Mode == "Solo" ? "Enemies.Offline" : "Enemies.Online")}  ·  {Loc.T("Tech.AllSections")}";
        bool showChance = ChanceToggle.IsChecked == true;
        ChanceNote.Visibility = showChance ? Visibility.Visible : Visibility.Collapsed;
        var names = Episode == 1 ? TechniqueCatalog.Episode1Areas : TechniqueCatalog.Episode2Areas;
        SourcesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.7, GridUnitType.Star) });
        foreach (string difficulty in TechniqueCatalog.Difficulties)
            SourcesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i <= names.Count; i++) SourcesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddCell(0, 0, Loc.T("Farm.Zone"), Muted, ActiveBg, true);
        for (int d = 0; d < TechniqueCatalog.Difficulties.Length; d++)
            AddCell(0, d + 1, Loc.T("Tech.Diff." + TechniqueCatalog.Difficulties[d]), TextColor, ActiveBg, true);
        int available = 0, unknown = 0, matches = 0;
        for (int area = 0; area < names.Count; area++)
        {
            AddCell(area + 1, 0, Loc.T("Tech.Area." + names[area]), TextColor, CellBg);
            for (int d = 0; d < TechniqueCatalog.Difficulties.Length; d++)
            {
                var cell = _catalog.CommonSource(t.Id, Episode, Mode, TechniqueCatalog.Difficulties[d], area);
                switch (cell.State)
                {
                    case TechniqueSourceState.Available:
                        available++;
                        bool match = Target == 0 || cell.Contains(Target);
                        if (match) matches++;
                        string range = cell.Minimum == cell.Maximum ? cell.Minimum.ToString(CultureInfo.CurrentCulture) :
                            $"{cell.Minimum}–{cell.Maximum}";
                        string? chanceText = null;
                        if (showChance)
                        {
                            var chance = _catalog.CommonDiskChance(t.Id, Episode, Mode, TechniqueCatalog.Difficulties[d], area, Target);
                            chanceText = chance is double p ? p.ToString("P3", CultureInfo.CurrentCulture) : "?";
                        }
                        AddCell(area + 1, d + 1, range, match ? Green : Muted, Target > 0 && match ? ActiveBg : CellBg,
                            Target > 0 && match, chanceText);
                        break;
                    case TechniqueSourceState.Unavailable:
                        AddCell(area + 1, d + 1, "—", Muted, CellBg); break;
                    default:
                        unknown++;
                        AddCell(area + 1, d + 1, "?", Amber, CellBg); break;
                }
            }
        }
        SourceStatus.Text = Target == 0 ? Loc.F("Tech.SourceCount", available, unknown) :
            Loc.F("Tech.SourceMatches", Target, matches, unknown);
    }

    private void AddCell(int row, int column, string text, Brush foreground, Brush background, bool bold = false, string? secondary = null)
    {
        var label = Label(text, foreground, 11, bold);
        if (column > 0) label.TextAlignment = TextAlignment.Center;
        UIElement content = label;
        if (secondary != null)
        {
            var stack = new StackPanel();
            stack.Children.Add(label);
            var chance = Label(secondary, secondary == "?" ? Amber : Muted, 10);
            chance.TextAlignment = TextAlignment.Center;
            chance.Margin = new Thickness(0, 2, 0, 0);
            stack.Children.Add(chance);
            content = stack;
        }
        var border = new Border { Background = background, CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 0, 3, 3), Padding = new Thickness(4, 6, 4, 6), Child = content };
        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        SourcesGrid.Children.Add(border);
    }
}
