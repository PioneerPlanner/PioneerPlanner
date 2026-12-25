using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

public partial class ShopEncyclopediaView : UserControl
{
    private readonly string _folder;
    private readonly EncyclopediaCatalog _items;
    private ShopCatalog _catalog;
    private bool _ready;
    private readonly int[] _subcategories = new int[3];
    private static readonly ShopKind[][] Groups = {
        new[] { ShopKind.Weapon },
        new[] { ShopKind.Armor, ShopKind.Shield, ShopKind.Unit },
        new[] { ShopKind.Consumable, ShopKind.Disk }
    };
    internal event Action<string>? ItemRequested;
    internal event Action<string>? TechniqueRequested;
    internal void NavigateToOffer(string id, ShopKind kind)
    {
        int tab = Array.FindIndex(Groups, group => group.Contains(kind));
        if (tab < 0) return;
        int previousTab = Tab, difficulty = Difficulty.SelectedIndex, section = Section.SelectedIndex;
        var categories = _subcategories.ToArray();
        string level = Level.Text, query = Query.Text;
        bool? otherLevels = OtherLevels.IsChecked;
        double offset = ResultScroll.VerticalOffset;
        LinkedSearch.Remember("Reference.ShopLink", () =>
        {
            _ready = false;
            Shops.SelectedIndex = previousTab;
            categories.CopyTo(_subcategories, 0);
            Difficulty.SelectedIndex = difficulty;
            Section.SelectedIndex = section;
            Level.Text = level;
            OtherLevels.IsChecked = otherLevels;
            Query.Text = query;
            RefreshLanguage();
            ResultScroll.ScrollToVerticalOffset(offset);
            FocusSearch();
        });
        _ready = false;
        Shops.SelectedIndex = tab;
        _subcategories[tab] = tab == 0 ? 0 : Array.IndexOf(Groups[tab], kind) + 1;
        var context = _catalog.FindOfferContext(id, kind, Math.Max(0, Difficulty.SelectedIndex),
            Math.Max(0, Section.SelectedIndex), TryLevel(out int currentLevel) ? currentLevel : 1);
        if (context is { } selected)
        {
            Difficulty.SelectedIndex = selected.Difficulty;
            Section.SelectedIndex = selected.Section;
            Level.Text = selected.Level.ToString(CultureInfo.InvariantCulture);
        }
        OtherLevels.IsChecked = true;
        Query.Text = id;
        RefreshLanguage();
    }
    internal sealed record ShopRow(string Id, string Name, string Category, string Levels,
        string Detail, string Price, bool Known, bool Active)
    {
        public string Color => Active ? "#85E5D2" : "#A2B5C9";
        public Visibility PriceVisibility => Price.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    internal ShopEncyclopediaView(string folder, EncyclopediaCatalog items)
    {
        _folder = folder;
        _items = items;
        _catalog = Read();
        InitializeComponent();
        ReferenceSearchShortcut.Attach(this, Query);
        IntegratedTabs.Apply(Shops, headersOnly: true);
        Section.ItemsSource = GameConstants.Sections;
        Section.SelectedIndex = 0;
        Difficulty.ItemsSource = new[] { "Normal", "Hard", "Very Hard", "Ultimate" };
        Difficulty.SelectedIndex = 0;
        RefreshLanguage();
    }

    private ShopCatalog Read() => ShopCatalog.Load(_folder, id => _items.Find(id)?.Parameters);
    private int Tab => Math.Max(0, Shops.SelectedIndex);
    private static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    private static string Title(ShopKind kind) => Loc.T(kind == ShopKind.Disk ? "Shop.Disk" : "Items." + kind);
    public void FocusSearch() => Query.Focus();

    public void RefreshLanguage()
    {
        _ready = false;
        try
        {
            CategoryPanel.Visibility = Show(Tab != 0);
            Category.ItemsSource = Groups[Tab].Select(Title).Prepend(Loc.T("Items.All")).ToArray();
            Category.SelectedIndex = _subcategories[Tab];
        }
        finally { _ready = true; }
        Refresh();
    }

    private void Shop_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || Shops.SelectedIndex < 0) return;
        _ready = false;
        Query.Clear();
        RefreshLanguage();
    }

    private void Context_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        _subcategories[Tab] = Math.Max(0, Category.SelectedIndex);
        Refresh();
    }

    private void Input_Changed(object sender, TextChangedEventArgs e) { if (_ready) Refresh(); }
    private void Option_Changed(object sender, RoutedEventArgs e) { if (_ready) Refresh(); }
    private void Clear_Click(object sender, RoutedEventArgs e) { Query.Clear(); FocusSearch(); }
    private void Reload_Click(object sender, RoutedEventArgs e) { _catalog = Read(); Refresh(); }
    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        LinkedSearch.Clear();
        _ready = false;
        Array.Clear(_subcategories);
        Query.Clear();
        Level.Text = "1";
        Section.SelectedIndex = Difficulty.SelectedIndex = 0;
        OtherLevels.IsChecked = false;
        RefreshLanguage();
    }
    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ShopRow { Known: true } row }) return;
        if (TechniqueCatalog.Definitions.Any(t => t.DiskId == row.Id)) TechniqueRequested?.Invoke(row.Id);
        else ItemRequested?.Invoke(row.Id);
    }

    private bool TryLevel(out int value) =>
        int.TryParse(Level.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value is >= 1 and <= 200;
    private void Move(int delta) =>
        Level.Text = (TryLevel(out int n) ? Math.Clamp(n + delta, 1, 200) : 1).ToString(CultureInfo.InvariantCulture);
    private void Lower_Click(object sender, RoutedEventArgs e) => Move(-1);
    private void Higher_Click(object sender, RoutedEventArgs e) => Move(1);

    private void Refresh()
    {
        int sub = _subcategories[Tab];
        var kinds = sub == 0 ? Groups[Tab] : new[] { Groups[Tab][sub - 1] };
        SectionPanel.Visibility = Show(Tab == 0);
        DifficultyPanel.Visibility = Show(Tab == 0 || kinds.Contains(ShopKind.Armor) || kinds.Contains(ShopKind.Shield));
        PriceNote.Visibility = Show(Tab == 2);
        int difficulty = Math.Max(0, Difficulty.SelectedIndex), section = Math.Max(0, Section.SelectedIndex);
        bool valid = TryLevel(out int level);
        LevelError.Visibility = Show(!valid);
        Warning.Visibility = Reload.Visibility = Empty.Visibility = Visibility.Collapsed;
        Summary.Text = "";
        Results.ItemsSource = null;
        ResultScroll.ScrollToTop();
        CurrentHeading.Text = valid ? Loc.F("Shop.Current", level) : "—";
        if (!valid) return;
        if (!_catalog.HasData(kinds[0], difficulty, section))
        {
            Warning.Text = Loc.F("Shop.Missing", ShopCatalog.FileFor(kinds[0], difficulty));
            Warning.Visibility = Reload.Visibility = Visibility.Visible;
            return;
        }
        if (Tab == 0 && _catalog.IrregularWeights(level, difficulty, section))
        {
            Warning.Text = Loc.T("Shop.WeightWarning");
            Warning.Visibility = Visibility.Visible;
        }
        string query = Query.Text.Trim();
        bool Matches(string value) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(value, query,
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        var rows = new List<ShopRow>();
        int possible = 0;
        foreach (var kind in kinds)
        foreach (var offer in _catalog.Query(kind, level, difficulty, section, OtherLevels.IsChecked == true))
        {
            if (offer.Active) possible++;
            var item = _items.Find(offer.Id);
            if (query.Length > 0 && !Matches(offer.Id) && (item == null ||
                (!Matches(item.EnglishName) && !Matches(item.FrenchName)))) continue;
            var name = item?.EnglishName ?? Loc.F("Shop.Unknown", offer.Id);
            string detail = !offer.Active ? Loc.T("Shop.Excluded") :
                offer.DiskLevels is ShopRange disk ? Loc.F("Shop.DiskLevel", disk) :
                offer.Grind is ShopRange grind ? Loc.F("Shop.Grind", grind.Low, grind.High) :
                (kind is ShopKind.Armor or ShopKind.Shield) && item != null &&
                    EquipmentTables.Number(item.Parameters, "RequiredLevel", 199) is int required ?
                        Loc.F("Shop.Equip", required + 1) :
                Loc.T(offer.Fixed ? "Shop.Fixed" : "Shop.Random");
            var price = offer.Price is ShopRange p
                ? (p.Low == p.High ? $"{p.Low:N0}" : $"{p.Low:N0}–{p.High:N0}") + " Meseta" : "";
            rows.Add(new(offer.Id, name, Title(kind), string.Join(", ", offer.Levels.Select(x => x.ToString())),
                detail, price, item != null || TechniqueCatalog.Definitions.Any(t => t.DiskId == offer.Id), offer.Active));
        }
        Results.ItemsSource = rows.OrderByDescending(row => row.Active).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray();
        Summary.Text = Loc.F("Shop.Summary", possible, level, rows.Count);
        Empty.Text = Loc.T(kinds.Length == 1 && kinds[0] == ShopKind.Unit && level < 11 && query.Length == 0 &&
            OtherLevels.IsChecked != true ? "Shop.NoUnits" : "Shop.Empty");
        Empty.Visibility = Show(rows.Count == 0);
    }
}
