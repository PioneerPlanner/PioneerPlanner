using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal sealed class DiagnosticsWindow : Window
{
    internal static void Open(Window? owner, string? module = null)
    {
        var dialog = new DiagnosticsWindow(module);
        if (owner != null) dialog.Owner = owner;
        dialog.ShowDialog();
    }

    private DiagnosticsWindow(string? module)
    {
        Title = Loc.T("Diagnostics.Title"); Width = 680; Height = 520; MinWidth = 460; MinHeight = 340;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(11,18,32)); Foreground = Brushes.White;
        var root = new DockPanel { Margin = new Thickness(18) }; Content = root;
        var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
        top.Children.Add(new TextBlock { Text = Loc.T("Diagnostics.Hint"), Foreground = Brushes.LightGray,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,10) });
        var select = new ComboBox { MinHeight = 34, Margin = new Thickness(0,0,0,10) }; top.Children.Add(select);
        var actions = new WrapPanel { Margin = new Thickness(0,10,0,0) }; DockPanel.SetDock(actions, Dock.Bottom); root.Children.Add(actions);
        var copy = new Button { Content = Loc.T("Diagnostics.Copy"), Margin = new Thickness(0,0,6,0) };
        var save = new Button { Content = Loc.T("Diagnostics.Save"), Margin = new Thickness(0,0,6,0) };
        var close = new Button { Content = Loc.T("Diagnostics.Close"), IsCancel = true };
        actions.Children.Add(copy); actions.Children.Add(save); actions.Children.Add(close);
        var preview = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FontFamily = new FontFamily("Consolas"), FontSize = 12 }; root.Children.Add(preview);
        var entries = LocalDiagnostics.Snapshot(module);
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            select.Items.Add($"{i + 1}. {Loc.T("Diagnostics.Module." + entry.Module)} — {Loc.T("Diagnostics.Outcome." + entry.Outcome)}");
        }
        void Update()
        {
            int index = select.SelectedIndex;
            bool available = index >= 0 && index < entries.Length;
            preview.Text = available ? entries[index].Text : Loc.T("Diagnostics.Empty");
            copy.IsEnabled = save.IsEnabled = available;
        }
        select.SelectionChanged += (_,_) => Update();
        if (entries.Length > 0) select.SelectedIndex = 0;
        Update();
        copy.Click += (_,_) => {
            try { Clipboard.SetText(preview.Text); MessageBox.Show(this, Loc.T("Diagnostics.Copied"), Title); }
            catch (Exception) { MessageBox.Show(this, Loc.T("Diagnostics.ActionError"), Title); }
        };
        save.Click += (_,_) => {
            try {
                var dialog = new SaveFileDialog { Filter = Loc.T("Diagnostics.Filter"), DefaultExt = ".txt", AddExtension = true,
                    FileName = "PioneerPlanner-diagnostic.txt" };
                if (dialog.ShowDialog(this) == true) { SafeUserExport.Write(dialog.FileName, preview.Text, new UTF8Encoding(false)); MessageBox.Show(this, Loc.T("Diagnostics.Saved"), Title); }
            } catch (Exception) { MessageBox.Show(this, Loc.T("Diagnostics.ActionError"), Title); }
        };
    }
}
