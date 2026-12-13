using PioneerPlanner.Services;
using PioneerPlanner.Localization;
using System.Windows;
using System.Linq;
using System;
using System.Text.Json;
using PioneerPlanner.Models;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Controls;

namespace PioneerPlanner.Views
{
    public partial class CreateCharacterWindow : Window
    {
        private sealed class SectionChoice
        {
            public string Name { get; init; } = "";
            public Brush ColorBrush { get; init; } = Brushes.White;
            public override string ToString() => Name;
        }

        private readonly List<SectionChoice> _sectionChoices;
        private readonly Character? _existingCharacter;
        public Character? CreatedCharacter { get; private set; }
        internal Action<Character>? CommitEdit { get; set; }
        public CreateCharacterWindow() : this(null) { }
        public CreateCharacterWindow(Character? character)
        {
            InitializeComponent();
            NumericInput.Attach(LevelInput);
            _existingCharacter = character;
            ClassInput.ItemsSource = GameConstants.Classes;
            _sectionChoices = GameConstants.Sections
                .Select(name => new SectionChoice
                {
                    Name = name,
                    ColorBrush = SectionIdIcon.ColorFor(name)
                })
                .ToList();
            SectionInput.ItemsSource = _sectionChoices;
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
            textFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            textFactory.SetBinding(TextBlock.TextProperty, new Binding(nameof(SectionChoice.Name)));
            textFactory.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(SectionChoice.ColorBrush)));
            rowFactory.AppendChild(textFactory);
            sectionTemplate.VisualTree = rowFactory;
            SectionInput.ItemTemplate = sectionTemplate;
            ClassInput.SelectedIndex = 0;
            SectionInput.SelectedIndex = 0;
            if (character != null)
            {
                Title = Loc.T("L039");
                FormTitle.Text = Title;
                FormSubtitle.Text = Loc.T("L040");
                ConfirmButton.Content = Loc.T("L041");
                NameInput.Text = character.Name;
                ClassInput.SelectedIndex = Array.FindIndex(GameConstants.Classes, c => string.Equals(c, character.ClassName, StringComparison.OrdinalIgnoreCase));
                SectionInput.SelectedIndex = Array.FindIndex(GameConstants.Sections, c => string.Equals(c, character.SectionId, StringComparison.OrdinalIgnoreCase));
                LevelInput.Text = character.Level.ToString();
                OnlineInput.IsChecked = character.IsOnline;
            }
            NameInput.TextChanged += (_, _) => UpdateSectionId();
            if (character == null) UpdateSectionId();
            NameInput.Focus();
        }
        private void UpdateSectionId()
        {
            string name = NameInput.Text.Trim();
            if (name.Length == 0 || name.Any(c => c < 32 || c > 126)) return;
            SectionInput.SelectedIndex = name.Sum(c => (int)c) % GameConstants.Sections.Length;
        }
        private void CreateButton_Click(object sender, RoutedEventArgs e)
        {
            string name = NameInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(name)) { MessageBox.Show(this, Loc.T("L042")); return; }
            if (!int.TryParse(LevelInput.Text, out int level) || level < 1 || level > 200) { MessageBox.Show(this, Loc.T("L043")); return; }
            if (ClassInput.SelectedItem is not string className || SectionInput.SelectedItem is not SectionChoice sectionChoice) { MessageBox.Show(this, Loc.T("L044")); return; }
            var character = _existingCharacter == null ? new Character() : JsonSerializer.Deserialize<Character>(JsonSerializer.Serialize(_existingCharacter))!;
            character.Name = name;
            character.ClassName = className;
            character.SectionId = sectionChoice.Name;
            character.Level = level;
            character.IsOnline = OnlineInput.IsChecked == true;
            try { CommitEdit?.Invoke(character); }
            catch (Exception ex) { MessageBox.Show(this, Loc.T("L036") + ex.Message); return; }
            CreatedCharacter = character;
            DialogResult = true;
        }
    }
}
