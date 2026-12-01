using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
namespace PioneerPlanner.Views;
public class SettingsWindow : Window
{
    public SettingsWindow()
    {
        Title = Loc.T("L001"); Width=420; SizeToContent=SizeToContent.Height; ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner; Background=new SolidColorBrush(Color.FromRgb(11,18,32)); Foreground=Brushes.White;
        var panel=new StackPanel { Margin=new Thickness(24) }; Content=panel;
        panel.Children.Add(new TextBlock { Text=Loc.T("L104"), Foreground=Brushes.White, FontSize=18, Margin=new Thickness(0,0,0,16) });
        var choice=new ComboBox { ItemsSource=new[]{"Français","English"}, SelectedIndex=Loc.Language=="fr"?0:1, MinHeight=36, Foreground=Brushes.White }; panel.Children.Add(choice);
        var apply=new Button { Content=Loc.T("L105"), Margin=new Thickness(0,16,0,0), MinHeight=36 }; panel.Children.Add(apply);
        apply.Click+=(_,_)=> { try { Loc.SetLanguage(choice.SelectedIndex==0?"fr":"en"); DialogResult=true; } catch(Exception ex) { MessageBox.Show(this,Loc.T("L106")+ex.Message); } };
    }
}
