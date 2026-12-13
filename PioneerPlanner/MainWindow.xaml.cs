using PioneerPlanner.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Media;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

namespace PioneerPlanner
{
    public partial class MainWindow : Window
    {
        private readonly CharacterService _characterService;
        private readonly EncyclopediaLayoutPreferences? _layoutPreferences;
        private readonly WindowPlacementPreferences? _windowPreferences;
        private readonly DisplayPreferences? _displayPreferences;
        private List<Character> _characters = new();
        private bool _ready;
        private EncyclopediaCatalog? _itemCatalog;
        private EnemyCatalog? _enemyCatalog;
        private EncyclopediaPreviewWindow? _referencePreview;
        private EncyclopediaCatalog LoadItems() => _itemCatalog ??= new GameDataService().LoadItemCatalog();
        private EnemyCatalog LoadEnemies() => _enemyCatalog ??= EnemyCatalog.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "Data", "enemies.json"));
        private enum Page { Home, Characters, Items, Enemies, Sheet, Optimizer, Mags, Drops }
        public MainWindow() : this(new CharacterService(), new EncyclopediaLayoutPreferences(LocalBackupService.Root),
            new WindowPlacementPreferences(LocalBackupService.Root), new DisplayPreferences(LocalBackupService.Root)) { }
        internal MainWindow(CharacterService service, EncyclopediaLayoutPreferences? layoutPreferences = null,
            WindowPlacementPreferences? windowPreferences = null, DisplayPreferences? displayPreferences = null)
        {
            _layoutPreferences = layoutPreferences;
            _windowPreferences = windowPreferences;
            _displayPreferences = displayPreferences;
            InitializeComponent();
            if (_windowPreferences?.Load() is { } savedWindow)
                SourceInitialized += (_, _) => MainWindowPlacement.Restore(this, savedWindow);
            // Display the build version from the project metadata; omit a possible Git commit suffix.
            var version = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            VersionLabel.Text = "Version " + (version?.Split('+')[0] ?? typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "—");
            _characterService = service;
            _session.Changed += UpdateRunning;
            foreach (var name in GameConstants.Classes) ClassFilter.Items.Add(new ComboBoxItem { Content = name });
            _ready = true;
            RefreshCharacters();
        }
        private void Mags_Click(object sender, RoutedEventArgs e)
        {
            OpenMags();
        }
        private void Optimizer_Click(object sender, RoutedEventArgs e)
        {
            OpenOptimizer();
        }
        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            string previousLanguage = Loc.Language;
            var dialog = new SettingsWindow { Owner = this };
            if (dialog.ShowDialog() == true && dialog.ReloadTools)
            {
                ResetTools(dialog.Restored);
                if (previousLanguage != Loc.Language)
                {
                    (ItemsHost.Content as ItemEncyclopediaView)?.RefreshLanguage();
                    (EnemiesHost.Content as EnemyEncyclopediaView)?.RefreshLanguage();
                    (DropsHost.Content as DropTableWorkspace)?.RefreshLanguage();
                    _referencePreview?.RefreshLanguage();
                }
                if (dialog.Restored)
                {
                    // A read failure after a restore must not leave actionable old rows.
                    _characters = new();
                    CharacterCount.Text = MaxLevelCount.Text = BuildCount.Text = "—";
                    ApplyFilters();
                }
                RefreshCharacters();
            }
        }
        private void Home_Click(object sender, RoutedEventArgs e) => ShowPage(Page.Home);
        private void Characters_Click(object sender, RoutedEventArgs e) => ShowPage(Page.Characters);
        private void Items_Click(object sender, RoutedEventArgs e)
        {
            var view = GetItemView();
            if (view == null) return;
            ShowPage(Page.Items);
            view.FocusSearch();
        }
        private ItemEncyclopediaView? GetItemView()
        {
            if (ItemsHost.Content is not ItemEncyclopediaView view)
            {
                EncyclopediaCatalog catalog;
                try
                {
                    catalog = LoadItems();
                }
                catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException
                    or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException
                    or InvalidOperationException or FormatException)
                {
                    // Leave the current page usable. A subsequent click retries the local load.
                    MessageBox.Show(this, Loc.T("Items.LoadError"), Loc.T("L005"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                try
                {
                    view = new ItemEncyclopediaView(catalog);
                    EncyclopediaColumnLayout.Restore(view, false, _layoutPreferences?.Load(false));
                    view.RestoreDisplay(_displayPreferences?.LoadItems());
                    view.EnemyRequested += OpenEnemyReference;
                    view.ItemRequested += id => OpenReferencePreview((preview, mode) => preview.TryPresentItem(id, mode));
                    ItemsHost.Content = view;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Loc.T("L100") + ex.GetBaseException().Message, Loc.T("L005"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return null;
                }
            }
            return view;
        }
        private void Enemies_Click(object sender, RoutedEventArgs e)
        {
            var view = GetEnemyView();
            if (view == null) return;
            ShowPage(Page.Enemies);
            view.FocusSearch();
        }
        private EnemyEncyclopediaView? GetEnemyView()
        {
            if (EnemiesHost.Content is not EnemyEncyclopediaView view)
            {
                try
                {
                    var enemyCatalog = LoadEnemies();
                    EncyclopediaCatalog? items = null;
                    try { items = LoadItems(); }
                    catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException
                        or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
                    {
                        // Drop data is optional; the monster stats remain accessible.
                    }
                    view = new EnemyEncyclopediaView(enemyCatalog, items);
                    EncyclopediaColumnLayout.Restore(view, true, _layoutPreferences?.Load(true));
                    view.RestoreDisplay(_displayPreferences?.LoadEnemies());
                    view.ItemRequested += OpenItemReference;
                    EnemiesHost.Content = view;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Loc.T("Enemies.LoadError") + "\n" + ex.GetBaseException().Message, Loc.T("Enemies.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
            }
            return view;
        }
        private void Drops_Click(object sender, RoutedEventArgs e)
        {
            if (DropsHost.Content is not DropTableWorkspace)
            {
                try
                {
                    var items = LoadItems();
                    if (!items.Drops.Available)
                    {
                        MessageBox.Show(this, Loc.T("Drops.Unavailable"), Loc.T("Farm.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    var workspace = new DropTableWorkspace(new DropTableCatalog(items, LoadEnemies()), new FarmCollection(LocalBackupService.Root));
                    workspace.EnemyRequested += r => OpenReference(r, enemy: true, modeOverride: 0);
                    workspace.ItemRequested += r => OpenReference(r, enemy: false, modeOverride: 0);
                    DropsHost.Content = workspace;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Loc.T("Drops.Unavailable") + "\n" + ex.GetBaseException().Message,
                        Loc.T("Farm.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            ShowPage(Page.Drops);
        }
        private void OpenEnemyReference(DropReference reference) => OpenReference(reference, enemy: true);
        private void OpenItemReference(DropReference reference) => OpenReference(reference, enemy: false);

        private void OpenReference(DropReference reference, bool enemy, int? modeOverride = null) =>
            OpenReferencePreview((preview, mode) => preview.TryPresent(reference, enemy, mode), modeOverride);

        private void OpenReferencePreview(Func<EncyclopediaPreviewWindow, int, bool> present, int? modeOverride = null)
        {
            EncyclopediaPreviewWindow? created = null;
            try
            {
                var preview = _referencePreview;
                if (preview == null)
                {
                    created = preview = new EncyclopediaPreviewWindow(LoadItems(), LoadEnemies())
                    {
                        Owner = this
                    };
                    // The existing item view uses several styles defined on MainWindow.
                    preview.Resources.MergedDictionaries.Add(Resources);
                }
                int mode = modeOverride ?? (EnemiesHost.Content as EnemyEncyclopediaView)?.CurrentModeIndex ?? 0;
                if (!present(preview, mode))
                {
                    created?.Close();
                    MessageBox.Show(this, Loc.T("Drops.LinkUnavailable"), Loc.T("Drops.PreviewTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (created != null)
                {
                    _referencePreview = preview;
                    preview.Closed += (_, _) => { if (ReferenceEquals(_referencePreview, preview)) _referencePreview = null; };
                    preview.Show(); // Modeless: the owner stays interactive.
                }
                if (preview.WindowState == WindowState.Minimized) preview.WindowState = WindowState.Normal;
                preview.Activate();
            }
            catch (Exception ex)
            {
                created?.Close();
                MessageBox.Show(this, Loc.T("L100") + ex.GetBaseException().Message, Loc.T("Drops.PreviewTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        private void ShowPage(Page page)
        {
            _page = page;
            PageScroll.Visibility = Visible(page == Page.Home);
            RosterScroll.Visibility = Visible(page == Page.Characters);
            ItemsHost.Visibility = Visible(page == Page.Items);
            EnemiesHost.Visibility = Visible(page == Page.Enemies);
            DropsHost.Visibility = Visible(page == Page.Drops);
            ToolsHost.Visibility = Visible(page is Page.Sheet or Page.Optimizer or Page.Mags);
            foreach (ToolSurface host in ToolsHost.Children)
                host.Visibility = Visible(page switch
                {
                    Page.Sheet => host.Child == _sheet,
                    Page.Optimizer => host.Child == _optimizer,
                    Page.Mags => host.Child == _mags,
                    _ => false
                });
            var active = (Brush)new BrushConverter().ConvertFromString("#20465C")!;
            var inactive = (Brush)new BrushConverter().ConvertFromString("#182638")!;
            var accent = (Brush)new BrushConverter().ConvertFromString("#5DE0F5")!;
            var normal = (Brush)new BrushConverter().ConvertFromString("#D9E7F5")!;
            foreach (var (button, target) in new[] { (HomeNav, Page.Home), (CharactersNav, Page.Characters), (ItemsNav, Page.Items), (EnemiesNav, Page.Enemies),
                (SheetNav, Page.Sheet), (OptimizerNav, Page.Optimizer), (MagsNav, Page.Mags), (DropsNav, Page.Drops) })
            {
                button.Background = page == target ? active : inactive;
                button.Foreground = page == target ? accent : normal;
            }
        }
        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (_ready) ApplyFilters();
        }
        private void ResetFilters_Click(object sender, RoutedEventArgs e)
        {
            CharacterSearch.Clear(); ClassFilter.SelectedIndex = 0; SortFilter.SelectedIndex = 0;
            ApplyFilters();
        }
        private void ApplyFilters()
        {
            string? className = ClassFilter.SelectedIndex > 0 ? (ClassFilter.SelectedItem as ComboBoxItem)?.Content as string : null;
            var visible = CharacterRoster.Filter(_characters, CharacterSearch.Text, className, SortFilter.SelectedIndex);
            CharacterList.ItemsSource = visible;
            RosterCount.Text = Loc.F("Roster.Count", visible.Count, _characters.Count);
            EmptyCharacterMessage.Text = Loc.T(_characters.Count == 0 ? "L015" : "Roster.NoResults");
            EmptyCharacterMessage.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        internal void RefreshCharacters()
        {
            try
            {
                _characters = _characterService.LoadCharacters();
                _optimizer?.SyncProfiles(_characters);
                foreach (var character in _characters)
                    if (_sheets.TryGetValue(character.Id, out var sheet)) sheet.SyncGoal(character.TargetBuild);
                CharacterCount.Text = _characters.Count.ToString("N0");
                MaxLevelCount.Text = _characters.Count(c => c.Level == 200).ToString("N0");
                BuildCount.Text = _characters.Count(c => !string.IsNullOrWhiteSpace(c.TargetBuild)).ToString("N0");
                ApplyFilters();
            }
            catch (Exception ex) { MessageBox.Show(this, Loc.T("L033") + ex.Message); }
        }
        private void CreateCharacter_Click(object sender, RoutedEventArgs e)
        {
            var window = new CreateCharacterWindow { Owner = this };
            if (window.ShowDialog() == true && window.CreatedCharacter != null)
            {
                try { _characterService.AddCharacter(window.CreatedCharacter); ResetFilters_Click(sender, e); RefreshCharacters(); }
                catch (Exception ex) { MessageBox.Show(Loc.T("L034") + ex.Message); }
            }
        }
        private void Details_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is Character character)
            {
                OpenSheet(character);
            }
        }
        private void EditCharacter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is Character character)
            {
                if (!CanDiscard(character.Id)) return;
                var window = new CreateCharacterWindow(character) { Owner = this, CommitEdit = edited => _characterService.UpdateCharacter(character, edited) };
                if (window.ShowDialog() == true && window.CreatedCharacter != null)
                {
                    try { ForgetSheet(character.Id); RefreshCharacters(); }
                    catch (Exception ex) { MessageBox.Show(Loc.T("L036") + ex.Message); }
                }
            }
        }
        private void DeleteCharacter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is Character character && MessageBox.Show(Loc.F("L030", character.Name), Loc.T("L038"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            {
                if (!CanDiscard(character.Id)) return;
                try { _characterService.DeleteCharacter(character); ForgetSheet(character.Id); RefreshCharacters(); }
                catch (Exception ex) { MessageBox.Show(Loc.T("L037") + ex.Message); }
            }
        }
    }
}
