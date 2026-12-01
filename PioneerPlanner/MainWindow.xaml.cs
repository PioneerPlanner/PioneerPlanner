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
        private List<Character> _characters = new();
        private bool _ready;
        public MainWindow()
        {
            InitializeComponent();
            // Display the build version from the project metadata; omit a possible Git commit suffix.
            var version = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            VersionLabel.Text = "Version " + (version?.Split('+')[0] ?? typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "—");
            _characterService = new CharacterService();
            foreach (var name in GameConstants.Classes) ClassFilter.Items.Add(new ComboBoxItem { Content = name });
            _ready = true;
            RefreshCharacters();
            LoadGameData();
        }
        private void Mags_Click(object sender, RoutedEventArgs e)
        {
            try { new MagEncyclopediaWindow { Owner = this }.ShowDialog(); }
            catch (Exception ex) { MessageBox.Show(this, Loc.T("L100") + ex.Message); }
        }
        private void Optimizer_Click(object sender, RoutedEventArgs e)
        {
            try { new CharacterOptimizerWindow(_characterService.LoadCharacters()) { Owner = this }.ShowDialog(); RefreshCharacters(); }
            catch (Exception ex) { MessageBox.Show(this, Loc.T("L100") + ex.Message); }
        }
        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SettingsWindow { Owner = this };
            if (dialog.ShowDialog() == true) { LoadGameData(); RefreshCharacters(); }
        }
        private void LoadGameData()
        {
            var data = new GameDataService();
            try { ItemCount.Text = data.CountItems().ToString("N0"); }
            catch (Exception ex) { ItemCount.Text = "--"; ItemCount.ToolTip = ex.Message; MessageBox.Show(Loc.T("L031") + ex.Message); }
            try { EnemyCount.Text = data.CountEnemies().ToString("N0"); }
            catch (Exception ex) { EnemyCount.Text = "--"; EnemyCount.ToolTip = ex.Message; MessageBox.Show(Loc.T("L032") + ex.Message); }
        }
        private void Home_Click(object sender, RoutedEventArgs e) => ShowPage(false);
        private void Characters_Click(object sender, RoutedEventArgs e) => ShowPage(true);
        private void ShowPage(bool roster)
        {
            HomePage.Visibility = roster ? Visibility.Collapsed : Visibility.Visible;
            CharactersPage.Visibility = roster ? Visibility.Visible : Visibility.Collapsed;
            var active = (Brush)new BrushConverter().ConvertFromString("#20465C")!;
            var inactive = (Brush)new BrushConverter().ConvertFromString("#182638")!;
            var accent = (Brush)new BrushConverter().ConvertFromString("#5DE0F5")!;
            var normal = (Brush)new BrushConverter().ConvertFromString("#D9E7F5")!;
            HomeNav.Background = roster ? inactive : active;
            HomeNav.Foreground = roster ? normal : accent;
            CharactersNav.Background = roster ? active : inactive;
            CharactersNav.Foreground = roster ? accent : normal;
            RefreshCharacters();
            PageScroll.ScrollToTop();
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
        private void RefreshCharacters()
        {
            try
            {
                _characters = _characterService.LoadCharacters();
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
                try { new CharacterDetailsWindow(character) { Owner = this }.ShowDialog(); RefreshCharacters(); }
                catch (Exception ex) { MessageBox.Show(Loc.T("L035") + ex.Message); }
            }
        }
        private void EditCharacter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is Character character)
            {
                var window = new CreateCharacterWindow(character) { Owner = this };
                if (window.ShowDialog() == true && window.CreatedCharacter != null)
                {
                    try { _characterService.UpdateCharacter(window.CreatedCharacter); RefreshCharacters(); }
                    catch (Exception ex) { MessageBox.Show(Loc.T("L036") + ex.Message); }
                }
            }
        }
        private void DeleteCharacter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is Character character && MessageBox.Show(Loc.F("L030", character.Name), Loc.T("L038"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            {
                try { _characterService.DeleteCharacter(character.Id); RefreshCharacters(); }
                catch (Exception ex) { MessageBox.Show(Loc.T("L037") + ex.Message); }
            }
        }
    }
}
