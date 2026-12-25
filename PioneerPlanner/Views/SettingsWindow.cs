using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using Microsoft.Win32;
using System.IO;
namespace PioneerPlanner.Views;
public class SettingsWindow : Window
{
    internal bool Restored { get; private set; }
    internal bool ReloadTools { get; private set; }

    private void ChangeLanguage(string language)
    {
        if (language != Loc.Language && Owner is MainWindow shell && shell.HasCalculators)
        {
            var answer = MessageBox.Show(this, Loc.T("Nav.Language"), Title, MessageBoxButton.YesNoCancel,
                MessageBoxImage.Warning, MessageBoxResult.Cancel);
            if (answer == MessageBoxResult.Cancel) return;
            if (answer == MessageBoxResult.No)
            {
                Loc.SavePreference(language);
                MessageBox.Show(this, Loc.T("Nav.Deferred"));
                DialogResult = true;
                return;
            }
            if (!shell.Idle(this)) return;
        }
        bool changed = language != Loc.Language;
        Loc.SetLanguage(language);
        ReloadTools = changed;
        DialogResult = true;
    }

    public SettingsWindow()
    {
        Title = Loc.T("L001"); Width=480; SizeToContent=SizeToContent.Height; ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner; MaxHeight=SystemParameters.WorkArea.Height; Background=new SolidColorBrush(Color.FromRgb(11,18,32)); Foreground=Brushes.White;
        var panel=new StackPanel { Margin=new Thickness(22) };
        void Divider() => panel.Children.Add(new Border { Background=new SolidColorBrush(Color.FromRgb(48,75,99)),
            Height=1, Margin=new Thickness(0,16,0,12) });
        Content=new ScrollViewer { Content=panel, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        panel.Children.Add(new TextBlock { Text=Loc.T("L104"), Foreground=Brushes.White, FontSize=18, Margin=new Thickness(0,0,0,16) });
        var choice=new ComboBox { ItemsSource=new[]{"Français","English"}, SelectedIndex=Loc.PreferredLanguage=="fr"?0:1, MinHeight=36, Foreground=Brushes.White }; panel.Children.Add(choice);
        var apply=new Button { Content=Loc.T("L105"), Margin=new Thickness(0,16,0,0), MinHeight=36 }; panel.Children.Add(apply);
        ActionIcon.Apply(apply, "IconCheck");
        Divider();
        var sizeTitle = new TextBlock { Text=Loc.T("Display.Size"), FontSize=18, Foreground=Brushes.White };
        panel.Children.Add(sizeTitle);
        var sizeHint = new TextBlock { TextWrapping=TextWrapping.Wrap, Foreground=Brushes.LightGray, Margin=new Thickness(0,8,0,10) };
        panel.Children.Add(sizeHint);
        var sizeChoice = new ComboBox { ItemsSource=new[] { Loc.T("Display.Compact"), Loc.T("Display.Standard"), Loc.T("Display.Comfort") }, MinHeight=36 };
        System.Windows.Automation.AutomationProperties.SetLabeledBy(sizeChoice, sizeTitle);
        panel.Children.Add(sizeChoice);
        var sizeApply = new Button { Content=Loc.T("Display.Apply"), MinHeight=36, Margin=new Thickness(0,8,0,0) };
        ActionIcon.Apply(sizeApply, "IconCheck", "PioneerPrimary");
        panel.Children.Add(sizeApply);
        void RefreshSize()
        {
            if (Owner is not MainWindow shell) return;
            sizeChoice.SelectedIndex = (int)shell.CurrentSize;
            sizeChoice.IsEnabled = shell.CanSaveSize;
            sizeHint.Text = Loc.T(shell.CanSaveSize ? "Display.Hint" : "Display.Pending");
            sizeApply.IsEnabled = false;
        }
        Loaded += (_, _) => RefreshSize();
        sizeChoice.SelectionChanged += (_, _) =>
            sizeApply.IsEnabled = Owner is MainWindow shell && shell.CanSaveSize &&
                sizeChoice.SelectedIndex >= 0 && sizeChoice.SelectedIndex != (int)shell.CurrentSize;
        sizeApply.Click += (_, _) =>
        {
            if (Owner is MainWindow shell && !shell.TryApplySize((InterfaceSize)sizeChoice.SelectedIndex))
                MessageBox.Show(this, Loc.T("Display.Failed"), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            RefreshSize();
        };
        Divider();
        panel.Children.Add(new TextBlock { Text=Loc.T("InterfaceReset.Title"), FontSize=18, Foreground=Brushes.White });
        panel.Children.Add(new TextBlock { Text=Loc.T("InterfaceReset.Hint"), TextWrapping=TextWrapping.Wrap, Foreground=Brushes.LightGray, Margin=new Thickness(0,8,0,10) });
        var resetInterface = new Button { Content=Loc.T("InterfaceReset.Button"), MinHeight=36 };
        ActionIcon.Apply(resetInterface, "IconReset");
        resetInterface.Click += (_,_) => { ResetInterface(); if (Owner is MainWindow { CanSaveSize: false }) RefreshSize(); };
        panel.Children.Add(resetInterface);
        Divider();
        panel.Children.Add(new TextBlock { Text=Loc.T("Backup.Title"), FontSize=18, Foreground=Brushes.White });
        panel.Children.Add(new TextBlock { Text=Loc.T("Backup.Hint"), TextWrapping=TextWrapping.Wrap, Foreground=Brushes.LightGray, Margin=new Thickness(0,8,0,10) });
        var export=new Button { Content=Loc.T("Backup.Export"), MinHeight=36 };
        var import=new Button { Content=Loc.T("Backup.Import"), MinHeight=36, Margin=new Thickness(0,8,0,0) };
        ActionIcon.Apply(export, "IconExport");
        ActionIcon.Apply(import, "IconOpen");
        panel.Children.Add(export); panel.Children.Add(import);
        export.Click+=(_,_)=>ExportBackup();
        import.Click+=(_,_)=>RestoreBackup();
        Divider();
        panel.Children.Add(new TextBlock { Text=Loc.T("Diagnostics.Title"), FontSize=18, Foreground=Brushes.White });
        panel.Children.Add(new TextBlock { Text=Loc.T("Diagnostics.SettingsHint"), TextWrapping=TextWrapping.Wrap, Foreground=Brushes.LightGray, Margin=new Thickness(0,8,0,10) });
        var diagnostics = new Button { Content=Loc.T("Diagnostics.Title"), MinHeight=36 };
        diagnostics.Click += (_,_) => DiagnosticsWindow.Open(this);
        panel.Children.Add(diagnostics);
        apply.Click+=(_,_)=> { try { ChangeLanguage(choice.SelectedIndex==0?"fr":"en"); } catch(Exception ex) { MessageBox.Show(this,Loc.T("L106")+ex.Message); } };
    }

    private void ResetInterface()
    {
        if (Owner is not MainWindow shell) return;
        if (!MainWindow.Confirm(this, "InterfaceReset.Confirm")) return;
        bool success = shell.ResetInterfacePreferences();
        MessageBox.Show(this, Loc.T(success ? "InterfaceReset.Success" : "InterfaceReset.Error"), Title,
            MessageBoxButton.OK, success ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void ExportBackup()
    {
        var dialog=new SaveFileDialog { Filter=Loc.T("Backup.Filter"), DefaultExt=".ppbackup", AddExtension=true,
            FileName=$"PioneerPlanner-{DateTime.Now:yyyy-MM-dd}.ppbackup" };
        if(dialog.ShowDialog(this)!=true)return;
        try
        {
            if(!string.Equals(Path.GetExtension(dialog.FileName),".ppbackup",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Expected .ppbackup extension.");
            var snapshot=LocalBackupService.Capture(LocalBackupService.Root,Loc.PreferredLanguage);
            LocalBackupService.Write(dialog.FileName,snapshot);
            var counts = FarmCollection.ValidateBackup(snapshot.CollectionJson!);
            MessageBox.Show(this,Loc.F("Backup.ExportedCollection",LocalBackupService.Validate(snapshot),counts.Owned,counts.Priorities),Title);
        }
        catch(Exception ex){MessageBox.Show(this,Loc.T("Backup.Error")+ex.Message,Title);}
    }
    private void RestoreBackup()
    {
        var dialog=new OpenFileDialog { Filter=Loc.T("Backup.Filter"), CheckFileExists=true, Multiselect=false };
        if(dialog.ShowDialog(this)!=true)return;
        try
        {
            var snapshot=LocalBackupService.Read(dialog.FileName);
            int count = LocalBackupService.Validate(snapshot);
            string confirmation;
            if (snapshot.CollectionJson is { } json)
            {
                var counts = FarmCollection.ValidateBackup(json);
                confirmation = Loc.F("Backup.ConfirmCollection", count, counts.Owned, counts.Priorities);
                // The backup totals are not necessarily the totals visible in the farm table.
                // Failure to load the catalog must not prevent recovery of player data.
                try
                {
                    var drops = new GameDataService().LoadItemCatalog().Drops;
                    if (!drops.Available) confirmation += "\n\n" + Loc.T("Backup.CatalogUnavailable");
                    else
                    {
                        var outside = FarmCollection.CountOutsideCatalog(json, drops);
                        if (outside.Owned != 0 || outside.Priorities != 0)
                            confirmation += "\n\n" + Loc.F("Backup.OutsideCatalog", outside.Owned, outside.Priorities);
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.Collections.Generic.KeyNotFoundException)
                { confirmation += "\n\n" + Loc.T("Backup.CatalogUnavailable"); }
            }
            else confirmation = Loc.F("Backup.ConfirmLegacy", count);
            if(MessageBox.Show(this,confirmation,Title,
                MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if (Owner is MainWindow shell && (!shell.Idle(this) ||
                (shell.HasTools && !MainWindow.Confirm(this, "Nav.Reset")))) return;
            var recovery=LocalBackupService.Restore(LocalBackupService.Root,snapshot,Loc.PreferredLanguage,
                path => MessageBox.Show(this, Loc.F("Backup.QuarantineConfirm", path), Title,
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes);
            Restored = ReloadTools = true;
            Loc.Initialize();
            MessageBox.Show(this,Loc.F("Backup.Restored",recovery),Title);
            DialogResult=true; // existing main-window handler reloads the roster.
        }
        catch(OperationCanceledException) { }
        catch(Exception ex){MessageBox.Show(this,Loc.T("Backup.Error")+ex.Message,Title);}
    }
}
