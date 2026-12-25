using System;
using System.Linq;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

public partial class ItemEncyclopediaView : UserControl
{
    private readonly EncyclopediaCatalog _catalog;
    private EncyclopediaBrowser? _browser;
    private bool _refreshing;
    private DispatcherOperation? _categoryScroll, _resultScroll;
    private bool _expanded;
    private bool _familiesExpanded;
    private bool _renderedFamilies;
    private WeaponFilter _filter = new();
    private DefensiveFilter _armorFilter = new(), _shieldFilter = new();
    private ItemSection? _defenseExpanded, _renderedDefense;
    private bool _armorPanel, _shieldPanel;
    private UnitFilter _unitFilter = new();
    private bool _unitPanel, _unitExpanded, _renderedUnits;
    private ItemSection? _itemExpanded, _renderedItemExpanded;
    private string? _itemFamily;
    private ItemSection CurrentSection => (CategoryList.SelectedItem as ItemCategory)?.Section ?? ItemSection.All;
    private static bool IsDefense(ItemSection section) => section is ItemSection.Armor or ItemSection.Shield;
    private DefensiveFilter DefenseFor(ItemSection section) => section == ItemSection.Armor ? _armorFilter : _shieldFilter;
    private void SetDefense(ItemSection section, DefensiveFilter filter)
    {
        if (section == ItemSection.Armor) _armorFilter = filter;
        else if (section == ItemSection.Shield) _shieldFilter = filter;
    }
    private bool PanelExpanded(ItemSection section) => section == ItemSection.Armor ? _armorPanel : section == ItemSection.Shield ? _shieldPanel : section == ItemSection.Unit ? _unitPanel : _expanded;

    private void PopulateDefense(ItemSection section)
    {
        if (!IsDefense(section)) return;
        var filter = DefenseFor(section);
        var all = new Choice(-1, Loc.T("Weapon.Any"));
        bool wasRefreshing = _refreshing;
        _refreshing = true;
        try
        {
            DefenseFamilyFilter.ItemsSource = (section == ItemSection.Armor ? _browser!.ArmorCategories : _browser!.ShieldCategories)
                .Select(c => new Choice(c.Defense!.Value, c.Label)).Prepend(all).ToArray();
            DefenseFamilyFilter.SelectedValue = (object?)filter.Family ?? -1;
            DefenseStar.ItemsSource = Enumerable.Range(0, 13).Select(n => new Choice(n, n + " ★")).Prepend(all).ToArray();
            DefenseClass.ItemsSource = GameConstants.Classes.Select(c => new Choice(c, c)).Prepend(all).ToArray();
            DefenseLevel.ItemsSource = Enumerable.Range(1, 200).Select(n => new Choice(n, "≤ " + n)).Prepend(all).ToArray();
            DefenseAccess.ItemsSource = Enum.GetValues<DefenseScope>().Where(v => section == ItemSection.Shield || v != DefenseScope.NoOfficialRoute)
                .Select(v => new Choice(v, Loc.T("Defense.Scope." + v))).ToArray();
            DefenseOrder.ItemsSource = Enum.GetValues<DefenseSort>().Select(v => new Choice(v, Loc.T("Defense.Sort." + v))).ToArray();
            DefenseStar.SelectedValue = filter.Stars ?? -1;
            DefenseClass.SelectedValue = (object?)filter.Class ?? -1;
            DefenseLevel.SelectedValue = filter.MaxLevel ?? -1;
            DefenseAccess.SelectedValue = filter.Scope;
            DefenseOrder.SelectedValue = filter.Sort;
        }
        finally { _refreshing = wasRefreshing; }
    }

    private void DefenseFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing || _browser == null || !IsDefense(CurrentSection)) return;
        static object? Selected(ComboBox box) => (box.SelectedItem as Choice)?.Value;
        if (Selected(DefenseAccess) is not DefenseScope scope || Selected(DefenseOrder) is not DefenseSort sort) return;
        var section = CurrentSection;
        var previous = DefenseFor(section);
        SetDefense(section, previous with { Family = Selected(DefenseFamilyFilter) as DefenseFamily?, Stars = Selected(DefenseStar) is int n && n >= 0 ? n : null,
            Class = Selected(DefenseClass) as string, MaxLevel = Selected(DefenseLevel) is int l && l > 0 ? l : null,
            Scope = scope, Sort = sort });
        RefreshCategories(section);
        RefreshResults(selectFirst: previous.Sort != sort);
    }
    private void PopulateUnits()
    {
        // SelectedValuePath uses WPF's dynamic converter. Keep each combo's
        // values homogeneous: unit families are strings, stars are integers.
        var allFamilies = new Choice(string.Empty, Loc.T("Weapon.Any"));
        var allStars = new Choice(-1, Loc.T("Weapon.Any"));
        bool wasRefreshing = _refreshing;
        _refreshing = true;
        try
        {
            UnitFamilyFilter.ItemsSource = _browser!.UnitCategories.Select(c => new Choice(c.UnitFamily!, c.Label)).Prepend(allFamilies).ToArray();
            UnitStar.ItemsSource = Enumerable.Range(0, 13).Select(n => new Choice(n, n + " ★")).Prepend(allStars).ToArray();
            UnitAccess.ItemsSource = Enum.GetValues<UnitScope>().Select(v => new Choice(v, Loc.T("Unit.Scope." + v))).ToArray();
            UnitOrder.ItemsSource = Enum.GetValues<UnitSort>().Select(v => new Choice(v, Loc.T("Unit.Sort." + v))).ToArray();
            UnitFamilyFilter.SelectedValue = _unitFilter.Family ?? string.Empty;
            UnitStar.SelectedValue = _unitFilter.Stars ?? -1;
            UnitAccess.SelectedValue = _unitFilter.Scope;
            UnitOrder.SelectedValue = _unitFilter.Sort;
        }
        finally { _refreshing = wasRefreshing; }
    }

    private void UnitFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing || _browser == null || CurrentSection != ItemSection.Unit) return;
        static object? Selected(ComboBox box) => (box.SelectedItem as Choice)?.Value;
        if (Selected(UnitAccess) is not UnitScope scope || Selected(UnitOrder) is not UnitSort sort) return;
        bool sortChanged = _unitFilter.Sort != sort;
        var family = Selected(UnitFamilyFilter) as string;
        _unitFilter = new UnitFilter(string.IsNullOrEmpty(family) ? null : family,
            Selected(UnitStar) is int stars && stars >= 0 ? stars : null, scope, sort);
        RefreshCategories(ItemSection.Unit);
        RefreshResults(selectFirst: sortChanged);
    }

    private sealed record Choice(object Value, string Label)
    {
        public override string ToString() => Label;
    }

    private void PopulateFilters()
    {
        var all = new Choice(-1, Loc.T("Weapon.Any"));
        FamilyFilter.ItemsSource = Enum.GetValues<WeaponFamily>()
            .Select(f => new Choice(f, _browser!.FamilyName(f))).OrderBy(x => x.Label).Prepend(all).ToArray();
        StarFilter.ItemsSource = Enumerable.Range(0, 13).Select(n => new Choice(n, n + " ★")).Prepend(all).ToArray();
        ClassFilter.ItemsSource = GameConstants.Classes.Select(c => new Choice(c, c)).Prepend(all).ToArray();
        AccessFilter.ItemsSource = Enum.GetValues<WeaponScope>().Select(v => new Choice(v, Loc.T("Weapon.Scope." + v))).ToArray();
        SortFilter.ItemsSource = Enum.GetValues<WeaponSort>().Select(v => new Choice(v, Loc.T("Weapon.Sort." + v))).ToArray();
        FamilyFilter.SelectedValue = (object?)_filter.Family ?? -1;
        StarFilter.SelectedValue = _filter.Stars ?? -1;
        ClassFilter.SelectedValue = (object?)_filter.Class ?? -1;
        AccessFilter.SelectedValue = _filter.Scope;
        SortFilter.SelectedValue = _filter.Sort;
    }

    private void WeaponFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        static object? Selected(ComboBox box) => (box.SelectedItem as Choice)?.Value;
        if (_refreshing || _browser == null || Selected(AccessFilter) is not WeaponScope scope ||
            Selected(SortFilter) is not WeaponSort sort) return;
        bool sortChanged = sort != _filter.Sort;
        _filter = new WeaponFilter(Selected(FamilyFilter) as WeaponFamily?,
            Selected(StarFilter) is int n && n >= 0 ? n : null, Selected(ClassFilter) as string, scope, sort);
        if (CategoryList.SelectedItem is ItemCategory { Section: ItemSection.Weapon })
            RefreshCategories(ItemSection.Weapon);
        RefreshResults(selectFirst: sortChanged);
    }

    private void ToggleFilters_Click(object sender, RoutedEventArgs e)
    {
        var section = CurrentSection;
        if (section == ItemSection.Armor) _armorPanel = !_armorPanel;
        else if (section == ItemSection.Shield) _shieldPanel = !_shieldPanel;
        else if (section == ItemSection.Unit) _unitPanel = !_unitPanel;
        else _expanded = !_expanded;
        UpdateFilterPanel(section);
    }

    private void ResetWeapons_Click(object sender, RoutedEventArgs e)
    {
        var section = CurrentSection;
        _refreshing = true;
        try
        {
            if (IsDefense(section)) { SetDefense(section, new DefensiveFilter()); PopulateDefense(section); }
            else if (section == ItemSection.Unit) { _unitFilter = new UnitFilter(); PopulateUnits(); }
            else { _filter = new WeaponFilter(); PopulateFilters(); }
            RefreshCategories(section);
        }
        finally { _refreshing = false; }
        RefreshResults();
    }

    private void UpdateFilterPanel(ItemSection section)
    {
        bool weapons = section == ItemSection.Weapon, defense = IsDefense(section), units = section == ItemSection.Unit, expanded = PanelExpanded(section);
        WeaponCommands.Visibility = weapons || defense || units ? Visibility.Visible : Visibility.Collapsed;
        WeaponPanel.Visibility = weapons && expanded ? Visibility.Visible : Visibility.Collapsed;
        DefensePanel.Visibility = defense && expanded ? Visibility.Visible : Visibility.Collapsed;
        UnitPanel.Visibility = units && expanded ? Visibility.Visible : Visibility.Collapsed;
        ToggleFilters.Content = Loc.T(expanded ? "Weapon.Hide" : "Weapon.Filters");
        ScopeHint.Text = Loc.T(weapons ? "Weapon.Hint" : "Items.Scope");
        var combos = defense ? new[] { DefenseFamilyFilter, DefenseStar, DefenseClass, DefenseLevel, DefenseAccess, DefenseOrder }
            : units ? new[] { UnitFamilyFilter, UnitStar, UnitAccess, UnitOrder }
            : new[] { FamilyFilter, StarFilter, ClassFilter, AccessFilter, SortFilter };
        var active = combos.Where(c => c.SelectedIndex > 0).Select(c => c.SelectedItem?.ToString());
        FilterSummary.Text = string.Join(" · ", active);
        FilterSummary.Visibility = (weapons || defense || units) && !expanded && FilterSummary.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        OrderHint.Text = (weapons && _filter.Sort != WeaponSort.Name || defense && DefenseFor(section).Sort != DefenseSort.Name || units && _unitFilter.Sort != UnitSort.Name) ? string.Empty : "A – Z";
    }

    internal ItemEncyclopediaView(EncyclopediaCatalog catalog)
    {
        _catalog = catalog;
        InitializeComponent();
        RefreshLanguage();
    }

    internal ItemDisplaySettings? CaptureDisplay() => BrowseHeader.Visibility == Visibility.Collapsed ? null :
        new(1, CurrentSection, _filter.Sort, _armorFilter.Sort, _shieldFilter.Sort, _unitFilter.Sort,
            _expanded, _armorPanel, _shieldPanel, _unitPanel);

    // Called on the newly created main view, not on the independent preview.
    internal void RestoreDisplay(ItemDisplaySettings? value)
    {
        if (value?.IsValid != true || BrowseHeader.Visibility == Visibility.Collapsed) return;
        _refreshing = true;
        try
        {
            _filter = _filter with { Sort = value.WeaponOrder };
            _armorFilter = _armorFilter with { Sort = value.ArmorOrder };
            _shieldFilter = _shieldFilter with { Sort = value.ShieldOrder };
            _unitFilter = _unitFilter with { Sort = value.UnitOrder };
            _expanded = value.WeaponPanel;
            _armorPanel = value.ArmorPanel;
            _shieldPanel = value.ShieldPanel;
            _unitPanel = value.UnitPanel;
            PopulateFilters();
            PopulateDefense(value.Section);
            PopulateUnits();
            RefreshCategories(value.Section, rebuild: true);
        }
        finally { _refreshing = false; }
        RefreshResults(selectFirst: true);
    }

    internal event Action<DropReference>? EnemyRequested;
    internal event Action<string>? ItemRequested;
    internal Func<string, bool>? CanOpenShop { get; set; }
    internal event Action<string>? ShopRequested;
    internal void RefreshShopLink()
    {
        ShopLink.Visibility = Results.SelectedItem is ItemRow row && CanOpenShop?.Invoke(row.Item.Id) == true
            ? Visibility.Visible : Visibility.Collapsed;
    }
    private FarmCollection? _collection;
    private bool _collectionSubscribed;
    internal event Action<string>? FarmRequested;
    internal void ConnectCollection(FarmCollection collection)
    {
        if (_collectionSubscribed && _collection != null) _collection.Changed -= CollectionChanged;
        _collectionSubscribed = false;
        _collection = collection;
        Loaded -= CollectionLoaded;
        Unloaded -= CollectionUnloaded;
        Loaded += CollectionLoaded;
        Unloaded += CollectionUnloaded;
        if (IsLoaded) CollectionLoaded(this, new RoutedEventArgs());
        RefreshCollectionActions();
    }
    private void CollectionLoaded(object sender, RoutedEventArgs e)
    {
        if (!_collectionSubscribed && _collection != null)
        {
            _collection.Changed += CollectionChanged;
            _collectionSubscribed = true;
        }
        RefreshCollectionActions();
    }
    private void CollectionUnloaded(object sender, RoutedEventArgs e)
    {
        if (_collectionSubscribed && _collection != null) _collection.Changed -= CollectionChanged;
        _collectionSubscribed = false;
    }
    private void CollectionChanged(string id)
    {
        if (Results.SelectedItem is ItemRow row && row.Item.Id == id) RefreshCollectionActions();
    }
    private void RefreshCollectionActions()
    {
        var row = Results.SelectedItem as ItemRow;
        bool available = _collection != null && row != null && _catalog.Drops.ForItem(row.Item.Id).Count > 0;
        CollectionActions.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        bool writable = available && _collection!.LoadError == null;
        OwnedMark.IsEnabled = PriorityMark.IsEnabled = writable;
        OwnedMark.IsChecked = available && _collection!.IsOwned(row!.Item.Id);
        PriorityMark.IsChecked = available && _collection!.IsPriority(row!.Item.Id);
        FarmLink.IsEnabled = writable && PriorityMark.IsChecked == true;
        FarmLink.Visibility = FarmLink.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        CollectionWarning.Visibility = available && !writable ? Visibility.Visible : Visibility.Collapsed;
    }
    private void CollectionMark_Click(object sender, RoutedEventArgs e)
    {
        if (_collection == null || Results.SelectedItem is not ItemRow row || _catalog.Drops.ForItem(row.Item.Id).Count == 0) return;
        try
        {
            if (ReferenceEquals(sender, OwnedMark)) _collection.SetOwned(row.Item.Id, OwnedMark.IsChecked == true);
            else _collection.SetPriority(row.Item.Id, PriorityMark.IsChecked == true);
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
        {
            MessageBox.Show(Loc.T("Farm.CollectionWriteError") + "\n" + ex.GetBaseException().Message, Loc.T("Farm.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        RefreshCollectionActions();
    }
    private void FarmLink_Click(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is ItemRow row && _collection?.IsPriority(row.Item.Id) == true) FarmRequested?.Invoke(row.Item.Id);
    }

    private void ShopLink_Click(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is ItemRow row) ShopRequested?.Invoke(row.Item.Id);
    }

    private void FactValue_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBlock block) RenderFactValue(block, block.DataContext as ItemFact);
    }
    private void FactValue_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBlock block) RenderFactValue(block, e.NewValue as ItemFact);
    }
    internal void RenderFactValue(TextBlock block, ItemFact? fact)
    {
        block.Inlines.Clear();
        if (fact == null) return;
        int offset = 0;
        foreach (var target in fact.Links)
        {
            if (target.Start < offset || target.Length <= 0 || target.Start > fact.Value.Length - target.Length) continue;
            if (target.Start > offset) block.Inlines.Add(new Run(fact.Value.Substring(offset, target.Start - offset)));
            var link = new Hyperlink(new Run(fact.Value.Substring(target.Start, target.Length)))
            { Foreground = DropLink.BrushOf("#63D8F0"), Cursor = Cursors.Hand };
            string id = target.ItemId;
            link.Click += (_, _) => ItemRequested?.Invoke(id);
            block.Inlines.Add(link);
            offset = target.Start + target.Length;
        }
        if (offset < fact.Value.Length) block.Inlines.Add(new Run(fact.Value[offset..]));
    }
    internal string PreviewTitle => ItemTitle.Text;

    // Used only on a separate instance hosted by the non-modal preview window.
    internal void UsePreviewLayout()
    {
        BrowseHeader.Visibility = CategoryCard.Visibility = ResultCard.Visibility = Visibility.Collapsed;
        CategorySplitter.Visibility = ResultSplitter.Visibility = Visibility.Collapsed;
        CategoryColumn.MinWidth = ResultColumn.MinWidth = 0;
        CategoryColumn.Width = CategoryGap.Width = ResultColumn.Width = ResultGap.Width = new GridLength(0);
        DropPanel.IsExpanded = DropPanel.Visibility == Visibility.Visible;
    }

    internal bool NavigateToItem(DropReference reference) => NavigateToItem(reference.ItemId);

    internal bool NavigateToItem(string itemId)
    {
        if (_browser == null || !_browser.Search(itemId, ItemSection.All).Any(r => r.Id == itemId)) return false;
        bool wasRefreshing = _refreshing;
        _refreshing = true;
        try
        {
            RefreshCategories(ItemSection.All);
            Query.Text = itemId;
        }
        finally { _refreshing = wasRefreshing; }
        RefreshResults(preferExactCode: true);
        if ((Results.SelectedItem as ItemRow)?.Id != itemId) return false;
        // RefreshResults -> ShowDetails -> RefreshDrops already clears the three
        // drop selectors, enemy search and pagination. Do not inherit the source
        // monster's context: an item preview must start with every drop source.
        return true;
    }

    private void OpenEnemy_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Documents.Hyperlink { DataContext: DropReference reference } && reference.IsEnemySource)
            EnemyRequested?.Invoke(reference);
    }

    internal void FocusSearch()
    {
        // The first navigation makes the host visible before its initial layout.
        if (!IsLoaded)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
                new System.Action(() => { if (IsVisible) Query.Focus(); }));
        }
        else Query.Focus();
        Query.SelectAll();
    }

    internal void RefreshLanguage()
    {
        var section = (CategoryList.SelectedItem as ItemCategory)?.Section ?? ItemSection.All;
        _refreshing = true;
        try
        {
            _browser = new EncyclopediaBrowser(_catalog, Loc.Language == "fr");
            PopulateFilters();
            PopulateDefense(section);
            PopulateUnits();
            RefreshCategories(section, rebuild: true);
        }
        finally { _refreshing = false; }
        RefreshResults();
    }

    // The family menu and the advanced combo share a single WeaponFilter.
    // Rebuild only when expansion or localization changes, preserving keyboard focus otherwise.
    private void RefreshCategories(ItemSection section, bool rebuild = false)
    {
        if (_browser == null) return;
        bool wasRefreshing = _refreshing;
        _refreshing = true;
        try
        {
            if (rebuild || _renderedFamilies != _familiesExpanded || _renderedDefense != _defenseExpanded || _renderedUnits != _unitExpanded || _renderedItemExpanded != _itemExpanded || CategoryList.ItemsSource == null)
            {
                CancelSelectionScroll(CategoryList);
                CategoryList.SelectedIndex = -1;
                CategoryList.ItemsSource = _browser.Categories.SelectMany<ItemCategory, ItemCategory>(c => c.Section switch
                {
                    ItemSection.Weapon => new[] { c with { Expanded = _familiesExpanded } }.Concat(
                        _familiesExpanded ? _browser.WeaponCategories : Array.Empty<ItemCategory>()),
                    ItemSection.Armor => new[] { c with { Expanded = _defenseExpanded == c.Section } }.Concat(
                        _defenseExpanded == c.Section ? _browser.ArmorCategories : Array.Empty<ItemCategory>()),
                    ItemSection.Shield => new[] { c with { Expanded = _defenseExpanded == c.Section } }.Concat(
                        _defenseExpanded == c.Section ? _browser.ShieldCategories : Array.Empty<ItemCategory>()),
                    ItemSection.Unit => new[] { c with { Expanded = _unitExpanded } }.Concat(
                        _unitExpanded ? _browser.UnitCategories : Array.Empty<ItemCategory>()),
                    ItemSection.Mag or ItemSection.Consumable or ItemSection.Other =>
                        new[] { c with { Expanded = _itemExpanded == c.Section } }.Concat(
                            _itemExpanded == c.Section ? _browser.ItemFamilies(c.Section) : Array.Empty<ItemCategory>()),
                    _ => new[] { c }
                }).ToArray();
                _renderedFamilies = _familiesExpanded;
                _renderedDefense = _defenseExpanded;
                _renderedUnits = _unitExpanded;
                _renderedItemExpanded = _itemExpanded;
            }
            var family = section == ItemSection.Weapon && _familiesExpanded ? _filter.Family : null;
            var defense = IsDefense(section) && _defenseExpanded == section ? DefenseFor(section).Family : null;
            var unitFamily = section == ItemSection.Unit && _unitExpanded ? _unitFilter.Family : null;
            var itemFamily = _itemExpanded == section ? _itemFamily : null;
            CategoryList.SelectedItem = CategoryList.Items.Cast<ItemCategory>()
                .Single(c => c.Section == section && c.Family == family && c.Defense == defense && c.UnitFamily == unitFamily && c.ItemFamily == itemFamily);
        }
        finally { _refreshing = wasRefreshing; }
        QueueSelectionScroll(CategoryList);
    }

    private void SetFamily(WeaponFamily? family)
    {
        _filter = _filter with { Family = family };
        bool wasRefreshing = _refreshing;
        _refreshing = true;
        try { FamilyFilter.SelectedValue = (object?)family ?? -1; }
        finally { _refreshing = wasRefreshing; }
    }

    private void CategoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing || _browser == null || CategoryList.SelectedItem is not ItemCategory category) return;
        var previous = e.RemovedItems.OfType<ItemCategory>().FirstOrDefault();
        if (category.Section == ItemSection.Weapon)
        {
            if (category.IsFamily) SetFamily(category.Family);
            else if (previous?.Section == ItemSection.Weapon) SetFamily(null);
            // Returning from another section restores the previous weapon filter.
            _familiesExpanded = true;
        }
        else _familiesExpanded = false;
        if (IsDefense(category.Section))
        {
            if (category.Defense.HasValue || previous?.Section == category.Section)
                SetDefense(category.Section, DefenseFor(category.Section) with { Family = category.Defense });
            _defenseExpanded = category.Section;
            PopulateDefense(category.Section);
        }
        else _defenseExpanded = null;
        if (category.Section == ItemSection.Unit)
        {
            if (category.UnitFamily != null || previous?.Section == ItemSection.Unit)
                _unitFilter = _unitFilter with { Family = category.UnitFamily };
            _unitExpanded = true;
            PopulateUnits();
        }
        else _unitExpanded = false;
        if (EncyclopediaBrowser.HasItemFamilies(category.Section))
        {
            _itemExpanded = category.Section;
            _itemFamily = category.ItemFamily;
        }
        else { _itemExpanded = null; _itemFamily = null; }
        RefreshCategories(category.Section);
        RefreshResults();
    }

    // A selected ListBoxItem does not raise SelectionChanged on a second click.
    // Handle the whole weapon root row before ListBoxItem or its arrow handles the click.
    private void CategoryPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(CategoryList, source) is ListBoxItem { Content: ItemCategory category } &&
            TryToggleCategory(category))
            e.Handled = true;
    }

    internal bool TryToggleCategory(ItemCategory category)
    {
        if (_refreshing || _browser == null || !category.IsExpandableRoot) return false;
        if (EncyclopediaBrowser.HasItemFamilies(category.Section))
        {
            _familiesExpanded = false;
            _defenseExpanded = null;
            _unitExpanded = false;
            _itemExpanded = _itemExpanded == category.Section ? null : category.Section;
            _itemFamily = null;
            RefreshCategories(category.Section);
            RefreshResults();
        }
        else if (category.IsWeaponRoot) ToggleWeaponFamilies();
        else if (category.Section == ItemSection.Unit)
        {
            _itemExpanded = null;
            _itemFamily = null;
            _familiesExpanded = false;
            _defenseExpanded = null;
            _unitExpanded = !_unitExpanded;
            PopulateUnits();
            RefreshCategories(category.Section);
            RefreshResults();
        }
        else
        {
            _familiesExpanded = false;
            _unitExpanded = false;
            _itemExpanded = null;
            _itemFamily = null;
            _defenseExpanded = _defenseExpanded == category.Section ? null : category.Section;
            PopulateDefense(category.Section);
            RefreshCategories(category.Section);
            RefreshResults();
        }
        return true;
    }

    private void ToggleFamilies_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { DataContext: ItemCategory category }) TryToggleCategory(category);
    }

    internal void ToggleWeaponFamilies()
    {
        if (_refreshing || _browser == null) return;
        _defenseExpanded = null;
        _unitExpanded = false;
        _itemExpanded = null;
        _itemFamily = null;
        _familiesExpanded = !_familiesExpanded;
        // Collapsing does not silently clear the family or any advanced filter.
        RefreshCategories(ItemSection.Weapon);
        RefreshResults();
    }

    private void FilterChanged(object sender, RoutedEventArgs e) => RefreshResults(sender == Query);

    private void RefreshResults(bool preferExactCode = false, bool selectFirst = false)
    {
        if (_refreshing || _browser == null || CategoryList.SelectedItem is not ItemCategory category) return;
        var previous = selectFirst ? null : (Results.SelectedItem as ItemRow)?.Id;
        UpdateFilterPanel(category.Section);
        var rows = _browser.Search(Query.Text, category.Section, _filter, IsDefense(category.Section) ? DefenseFor(category.Section) : null,
            category.Section == ItemSection.Unit ? _unitFilter : null, category.ItemFamily);
        _refreshing = true;
        try
        {
            // Cancel our pending request and detach the old selection before shrinking the list.
            CancelSelectionScroll(Results);
            Results.SelectedIndex = -1;
            Results.ItemsSource = rows;
            Results.SelectedItem = EncyclopediaBrowser.Select(rows, previous, preferExactCode ? Query.Text : null);
            ResultCount.Text = Loc.F(rows.Length == 1 ? "Items.OneResult" : "Items.Results", rows.Length);
            EmptyResults.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _refreshing = false; }
        QueueSelectionScroll(Results);
        ShowDetails();
    }

    private void CancelSelectionScroll(ListBox list)
    {
        if (list == Results)
        {
            _resultScroll?.Abort();
            _resultScroll = null;
        }
        else
        {
            _categoryScroll?.Abort();
            _categoryScroll = null;
        }
    }

    private void QueueSelectionScroll(ListBox list, bool focus = false)
    {
        CancelSelectionScroll(list);
        if (!list.IsLoaded || !list.IsVisible || list.SelectedItem is not object item) return;
        var source = list.ItemsSource;
        // A category/filter change can replace the source before WPF finishes layout.
        // Resolve the current item after layout, never retain an index into the old source.
        var operation = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (!list.IsLoaded || !list.IsVisible || !ReferenceEquals(list.ItemsSource, source) ||
                !ReferenceEquals(list.SelectedItem, item) || list.Items.IndexOf(item) < 0) return;
            list.ScrollIntoView(item);
            if (focus)
            {
                list.UpdateLayout();
                if (ReferenceEquals(list.ItemsSource, source) && ReferenceEquals(list.SelectedItem, item))
                    (list.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem)?.Focus();
            }
        }));
        if (list == Results) _resultScroll = operation;
        else _categoryScroll = operation;
    }

    private void SelectionChangedInList(object sender, SelectionChangedEventArgs e)
    {
        if (!_refreshing && _browser != null) ShowDetails();
    }

    private void ShowDetails()
    {
        var row = Results.SelectedItem as ItemRow;
        ItemTitle.Text = row?.Name ?? string.Empty;
        if(row?.Item.Category=="mag")
        {
            GameArt.Source=MagPortrait.Icon(row.Item.Id,row.Name,80).Source;
            GameArt.Width=GameArt.Height=80;
            GameArt.Visibility=Visibility.Visible;
        }
        else MagVisuals.ShowArt(GameArt,"Weapons",row?.Item.Category=="weapon"?row.Item.Id:null,144);
        RefreshShopLink();
        RefreshCollectionActions();
        bool isCell = row != null && EncyclopediaBrowser.IsMagCellItem(row.Item);
        bool compact = row?.Weapon != null || row?.Armor != null || row?.Shield != null || row?.Unit != null || row?.Section == ItemSection.Consumable || isCell;
        Facts.ItemTemplateSelector = new ItemDetailTemplateSelector((DataTemplate)Resources["WeaponFactTemplate"],
            (DataTemplate)Resources["ItemFactTemplate"], compact, Loc.Language == "fr");
        // Preserve the service's complete textual facts for tests and other consumers.
        // Replace only the redundant class list in this view.
        var visibleFacts = row == null ? null : _browser!.Facts(row)
            .Where(f => !EquipmentEligibility.Supports(row) || f.Label != Loc.T("Weapon.Classes")).ToArray();
        if (visibleFacts != null)
        {
            var view = CollectionViewSource.GetDefaultView(visibleFacts);
            bool french = Loc.Language == "fr";
            var grouping = new ItemDetailGroupDescription(french);
            foreach (var key in ItemDetailGroupDescription.Order)
                if (visibleFacts.Any(f => ItemDetailGroupDescription.GroupKey(f, french) == key))
                    grouping.GroupNames.Add(Loc.T("Items.DetailGroup." + key, french));
            view.GroupDescriptions.Add(grouping);
        }
        Facts.ItemsSource = visibleFacts;
        SourceNote.Text = Loc.T(row?.Shield != null ? "Shield.Source" : row?.Armor != null ? "Armor.Source" : row?.Weapon != null ? "Weapon.Source" : row?.Unit != null ? "Unit.Source" : row?.Section == ItemSection.Consumable ? "Consumable.Source" : isCell ? "CellFact.Source" : "Items.Source");
        Warning.Text = row?.Warning ?? string.Empty;
        Warning.Visibility = row?.Warning == null ? Visibility.Collapsed : Visibility.Visible;
        Details.Visibility = row == null ? Visibility.Collapsed : Visibility.Visible;
        EmptyDetails.Visibility = row == null ? Visibility.Visible : Visibility.Collapsed;
        Details.ScrollToTop();
        RefreshClassMatrix(row);
        RefreshDrops(row);
    }

    private System.Collections.Generic.IReadOnlyList<DropReference> _dropReferences = Array.Empty<DropReference>();
    private DropReference[] _filteredDrops = Array.Empty<DropReference>();
    private bool _refreshingDrops;
    private int _dropPage;

    private void RefreshDrops(ItemRow? row)
    {
        DropPanel.IsExpanded = false;
        DropFiltersPanel.IsExpanded = false;
        DropSection.Visibility = row == null ? Visibility.Collapsed : Visibility.Visible;
        _dropReferences = row == null ? Array.Empty<DropReference>() : _catalog.Drops.ForItem(row.Id);
        bool hasDrops = _dropReferences.Count > 0;
        DropPanel.Visibility = hasDrops ? Visibility.Visible : Visibility.Collapsed;
        DropSummary.Text = !_catalog.Drops.Available ? Loc.T("Drops.Unavailable") : !hasDrops
            ? Loc.T("Drops.None") : Loc.F("Drops.Count", _dropReferences.Count);
        int unconfirmed = _dropReferences.Count(r => r.IsAcquisitionUnconfirmed);
        DropAcquisitionWarning.Text = unconfirmed > 0 ? Loc.F("Drops.UnconfirmedSummary", unconfirmed) : "";
        DropAcquisitionWarning.Visibility = unconfirmed > 0 ? Visibility.Visible : Visibility.Collapsed;
        DropContextSummary.Visibility = hasDrops ? Visibility.Visible : Visibility.Collapsed;
        DropContextSummary.Text = hasDrops ? string.Join(" · ", _dropReferences.Select(r => r.Episode).Distinct().OrderBy(n => n)
            .Select(n => $"{Loc.T("Drops.Episode")} {n}")) + "\n" + string.Join(" · ", DropPresentation.Difficulties
            .Where(d => _dropReferences.Any(r => r.Difficulty == d)).Select(d => Loc.T("Drops.Difficulty." + d))) : "";
        DropSectionBadges.Children.Clear();
        foreach (var id in _dropReferences.Select(r => r.SectionId).Distinct().OrderBy(DropPresentation.SectionOrder))
        {
            var badge = SectionIdIcon.Badge(id, 13);
            badge.Margin = new Thickness(0, 0, 9, 3);
            badge.ToolTip = id;
            DropSectionBadges.Children.Add(badge);
        }
        _refreshingDrops = true;
        try
        {
            var any = new Choice(string.Empty, Loc.T("Drops.Any"));
            DropEpisodeFilter.ItemsSource = _dropReferences.Select(r => r.Episode).Distinct().OrderBy(n => n)
                .Select(n => new Choice(n.ToString(CultureInfo.InvariantCulture), $"{Loc.T("Drops.Episode")} {n}")).Prepend(any).ToArray();
            DropDifficultyFilter.ItemsSource = DropPresentation.Difficulties.Where(d => _dropReferences.Any(r => r.Difficulty == d))
                .Select(d => new Choice(d, Loc.T("Drops.Difficulty." + d))).Prepend(any).ToArray();
            DropSectionFilter.ItemsSource = _dropReferences.Select(r => r.SectionId).Distinct().OrderBy(DropPresentation.SectionOrder)
                .Select(id => new Choice(id, id)).Prepend(any).ToArray();
            DropEpisodeFilter.SelectedIndex = DropDifficultyFilter.SelectedIndex = DropSectionFilter.SelectedIndex = 0;
            DropQuery.Text = string.Empty;
        }
        finally { _refreshingDrops = false; }
        ApplyDropFilters();
    }

    private void DropFilterChanged(object sender, RoutedEventArgs e)
    {
        if (!_refreshingDrops && DropQuery != null && DropRows != null && DropSectionFilter != null && DropFiltersPanel != null && DropReset != null)
            ApplyDropFilters();
    }

    private void ApplyDropFilters()
    {
        static string? Value(ComboBox box) => (box.SelectedItem as Choice)?.Value as string;
        int? episode = int.TryParse(Value(DropEpisodeFilter), out var number) ? number : null;
        string? difficulty = Value(DropDifficultyFilter), section = Value(DropSectionFilter);
        _filteredDrops = DropPresentation.Filter(_dropReferences, episode, difficulty, section, DropQuery.Text);
        int active = DropPresentation.ActiveFilterCount(episode, difficulty, section, DropQuery.Text);
        DropFiltersPanel.Header = active == 0 ? Loc.T("Drops.Filters") : Loc.F("Drops.FiltersActive", active);
        DropReset.Visibility = active == 0 ? Visibility.Collapsed : Visibility.Visible;
        _dropPage = 0;
        RenderDropPage();
    }

    private void RenderDropPage()
    {
        int pages = DropPresentation.PageCount(_filteredDrops.Length);
        _dropPage = Math.Clamp(_dropPage, 0, pages - 1);
        DropRows.ItemsSource = DropPresentation.Page(_filteredDrops, _dropPage);
        DropFilteredCount.Text = Loc.F("Drops.FilteredCount", _filteredDrops.Length, _dropReferences.Count);
        DropNoMatches.Visibility = _filteredDrops.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        DropPager.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
        DropPrevious.IsEnabled = _dropPage > 0;
        DropNext.IsEnabled = _dropPage + 1 < pages;
        DropPageLabel.Text = Loc.F("Drops.Page", _dropPage + 1, pages);
    }

    private void ResetDropFilters_Click(object sender, RoutedEventArgs e)
    {
        _refreshingDrops = true;
        try
        {
            DropEpisodeFilter.SelectedIndex = DropDifficultyFilter.SelectedIndex = DropSectionFilter.SelectedIndex = 0;
            DropQuery.Text = string.Empty;
        }
        finally { _refreshingDrops = false; }
        ApplyDropFilters();
    }
    private void PreviousDropPage_Click(object sender, RoutedEventArgs e) { _dropPage--; RenderDropPage(); }
    private void NextDropPage_Click(object sender, RoutedEventArgs e) { _dropPage++; RenderDropPage(); }

    private void RefreshClassMatrix(ItemRow? row)
    {
        bool supported = EquipmentEligibility.Supports(row);
        ClassMatrixPanel.Visibility = supported ? Visibility.Visible : Visibility.Collapsed;
        ClassMatrixLegend.Text = string.Empty;
        if (!supported || row == null)
        {
            ClassMatrix.Children.Clear();
            return;
        }
        if (ClassMatrix.Children.Count == 0)
        {
            foreach (string name in GameConstants.Classes)
            {
                var label = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center };
                var tile = new Border { Tag = name, Margin = new Thickness(2), MinHeight = 29,
                    Padding = new Thickness(5, 4, 5, 4), CornerRadius = new CornerRadius(5),
                    Child = new Viewbox { StretchDirection = StretchDirection.DownOnly,
                        Stretch = Stretch.Uniform, Child = label } };
                ClassMatrix.Children.Add(tile);
            }
        }
        int compatible = 0;
        foreach (Border tile in ClassMatrix.Children)
        {
            string name = (string)tile.Tag;
            var label = (TextBlock)((Viewbox)tile.Child).Child;
            var state = EquipmentEligibility.ClassState(row, name);
            if (state == EligibilityState.Met) compatible++;
            string group = name.Substring(0, 2);
            string color = group == "HU" ? "#9B4D20" : group == "RA" ? "#25613B" : "#61458D";
            tile.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(state == EligibilityState.Met ? color : state == EligibilityState.Unknown ? "#514528" : "#25303D"));
            label.Foreground = state == EligibilityState.Met ? Brushes.White : state == EligibilityState.Unknown ? Brushes.Khaki : new SolidColorBrush(Color.FromRgb(164, 178, 192));
            label.Text = (state == EligibilityState.Unmet ? "× " : state == EligibilityState.Unknown ? "? " : "") + name;
            string description = name + " — " + Loc.T("Equip.Matrix." + state);
            tile.ToolTip = description;
            System.Windows.Automation.AutomationProperties.SetName(label, description);
        }
        ClassMatrixLegend.Text = string.Format(CultureInfo.CurrentUICulture, Loc.T("Equip.Matrix.Legend"), compatible);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        Query.Clear();
        FocusSearch();
    }

    private void View_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FocusSearch();
            e.Handled = true;
        }
        else if (Query.IsKeyboardFocused && (e.Key == Key.Down || e.Key == Key.Enter) && Results.SelectedItem != null)
        {
            QueueSelectionScroll(Results, focus: true);
            e.Handled = true;
        }
    }
}

// WPF can request a container from an old index after the ItemsSource shrinks.
// This panel is used only for the two flat encyclopedia lists (no grouping).
public sealed class EncyclopediaVirtualizingPanel : VirtualizingStackPanel
{
    protected override void BringIndexIntoView(int index)
    {
        var owner = ItemsControl.GetItemsOwner(this);
        if (owner == null || index < 0 || index >= owner.Items.Count) return;
        base.BringIndexIntoView(index);
    }
}

// Reuse the same four colors as DEF / POW / DEX / MIND in the character and MAG views.
public sealed class EquipmentStatBrush : IValueConverter
{
    private static readonly Brush[] Palette = GameConstants.StatColors.Select(hex =>
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return (Brush)brush;
    }).ToArray();

    private static Brush ResistanceBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static readonly Brush Fire = ResistanceBrush(0xF2, 0x85, 0x85);
    private static readonly Brush Ice = ResistanceBrush(0x76, 0xB5, 0xF5);
    private static readonly Brush Thunder = ResistanceBrush(0xEA, 0xC4, 0x5B);
    private static readonly Brush Dark = ResistanceBrush(0xAC, 0x8A, 0xEC);
    private static readonly Brush Light = ResistanceBrush(0xF1, 0xF1, 0xF1);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        "DFP" => Palette[0], "ATP" => Palette[1], "ATA" => Palette[2], "MST" => Palette[3],
        "Rarity" => Brushes.Gold, "Negative" => Brushes.LightCoral, "Positive" => Brushes.LightGreen,
        "EFR" => Fire, "EIC" => Ice, "ETH" => Thunder, "EDK" => Dark, "ELT" => Light,
        _ => Brushes.AliceBlue
    };
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
