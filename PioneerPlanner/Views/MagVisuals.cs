using PioneerPlanner.Services;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace PioneerPlanner.Views;
internal static class MagVisuals
{
    static Brush B(string s)=>(Brush)new BrushConverter().ConvertFromString(s)!;
    internal static void ShowArt(Image target,string folder,string? id,double size)
    {
        target.Source=null;
        target.Visibility=Visibility.Collapsed;
        if(id==null)return;
        if(LoadArt(folder,id) is { } source)
        {
            target.Source=source;
            target.Width=size;
            target.Height=folder=="Weapons"?106:size;
            target.Visibility=Visibility.Visible;
        }
    }
    static BitmapSource? LoadArt(string folder,string id)
    {
        var path=System.IO.Path.Combine(AppContext.BaseDirectory,"Assets",folder,id+".png");
        try
        {
            return PortraitCache.Get(path, static file =>
            {
                var bitmap=new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.UriSource=new Uri(file);
                bitmap.EndInit();
                return bitmap;
            });
        }
        catch(Exception ex) when(MagPortrait.Recoverable(ex)) { return null; }
    }
    internal static FrameworkElement Icon(string folder,string id,string label,double size=44)
    {
        if(folder=="Mags") return MagPortrait.Icon(id,label,size);
        if(LoadArt(folder,id) is { } source)
            return new Image{Source=source,Width=size,Height=size,Stretch=Stretch.Uniform,ToolTip=label};
        var grid=new Grid{Width=size,Height=size,ToolTip=label};
        grid.Children.Add(new Border{Background=B("#18354A"),CornerRadius=new CornerRadius(8),BorderBrush=B("#365269"),BorderThickness=new Thickness(1)});
        string[] symbols = GameConstants.PhotonBlastSymbols; string[] colors = GameConstants.PhotonBlastColors;
        int n; bool pb=folder=="PhotonBlasts"&&int.TryParse(id,out n); n=int.TryParse(id,out int k)?k:-1;
        grid.Children.Add(new TextBlock{Text=pb&&n>=0&&n<GameConstants.PhotonBlastNames.Length?symbols[n]:folder=="Mags"?"◇":"—",Foreground=B(pb&&n>=0&&n<GameConstants.PhotonBlastNames.Length?colors[n]:"#54D5EC"),FontSize=size*.55,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});return grid;
    }
    internal static FrameworkElement Badge(string folder,string id,string label,double size=32)
    {var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,8,2)};row.Children.Add(Icon(folder,id,label,size));row.Children.Add(new TextBlock{Text=label,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,0,0,0),TextWrapping=TextWrapping.Wrap});return row;}
}
