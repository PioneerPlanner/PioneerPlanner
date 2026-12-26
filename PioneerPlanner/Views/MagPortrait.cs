using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal static class MagPortrait
{
    static string T(string fr,string en)=>Loc.Language=="fr"?fr:en;
    static string Folder(string? root)=>Path.Combine(root ?? LocalBackupService.Root,"Illustrations","Mags");
    static BitmapSource Read(string file)
    {
        using var stream=File.OpenRead(file);
        if(stream.Length>12*1024*1024) throw new InvalidDataException();
        var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        if(frame.PixelWidth>4096 || frame.PixelHeight>4096) throw new InvalidDataException();
        stream.Position=0;
        var source=new BitmapImage();
        source.BeginInit();
        source.CacheOption=BitmapCacheOption.OnLoad;
        source.StreamSource=stream;
        if(frame.PixelWidth>=frame.PixelHeight) source.DecodePixelWidth=Math.Min(512,frame.PixelWidth);
        else source.DecodePixelHeight=Math.Min(512,frame.PixelHeight);
        source.EndInit();
        source.Freeze();
        return source;
    }
    internal static bool Recoverable(Exception ex)=>ex is IOException or InvalidDataException or UnauthorizedAccessException
        or NotSupportedException or ArgumentException or FormatException or InvalidOperationException or System.Runtime.InteropServices.COMException;
    internal static Image Icon(string id,string label,double size,string? profileRoot=null)
    {
        var image=new Image{Width=size,Height=size,Stretch=Stretch.Uniform,ToolTip=label};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        var custom=Folder(profileRoot);
        foreach(var folder in new[]{custom,Path.Combine(AppContext.BaseDirectory,"Assets","Mags")})
        {
            var path=Path.Combine(folder,id+".png");
            if(!File.Exists(path)) continue;
            try { image.Source=folder==custom ? Read(path) : PortraitCache.Get(path,Read);return image; }
            catch(Exception ex) when(Recoverable(ex)) { }
        }
        image.Source=Emblem(Convert.ToInt32(id.Substring(2),16));
        image.ToolTip=label+T(" · Pictogramme stylisé"," · Stylized icon");
        return image;
    }
    // Original symbolic designs. Shape and accent are stable across languages.
    static DrawingImage Emblem(int form)
    {
        string[] palette=["#5BE5FF","#FFA967","#AA95FF","#6DE6B7","#FF889F","#FFDB72","#85ADFF","#F691FF"];
        string[] wings=[
            "M38,45 L6,21 14,51 35,62Z M31,65 L15,57 24,76Z",
            "M36,51 Q0,48 22,14 L26,35 40,38Z M34,56 L7,54 21,71Z",
            "M39,45 L26,10 12,25 25,57Z M32,61 L11,39 9,66 25,79Z",
            "M37,42 L10,35 4,45 30,55Z M32,59 L7,54 15,64 33,69Z",
            "M36,50 Q25,12 8,25 Q7,48 36,50Z M34,54 Q5,57 17,78 Q35,73 34,54Z",
            "M38,46 L28,25 7,18 13,36Z M34,54 L9,42 27,81Z",
            "M39,45 L17,16 22,43 5,51 30,65Z",
            "M35,42 L17,31 6,42 19,54Z M32,58 L17,59 9,74 28,71Z",
            "M37,45 L18,10 21,36 4,34 16,60 31,61Z"];
        var accent=(SolidColorBrush)new BrushConverter().ConvertFromString(palette[form%8])!;
        var group=new DrawingGroup();
        using(var dc=group.Open())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(14,32,51)),null,new Rect(0,0,100,100),14,14);
            dc.DrawEllipse(null,new Pen(new SolidColorBrush(Color.FromRgb(39,70,91)),1),new Point(50,50),39,39);
            var metal=new LinearGradientBrush(Colors.White,accent.Color,90);
            var wing=Geometry.Parse(wings[(form/8)%wings.Length]);
            for(int i=0;i<2;i++){
                dc.DrawGeometry(metal,null,wing);
                if(i==0) dc.PushTransform(new ScaleTransform(-1,1,50,50));
            }
            dc.Pop();
            dc.DrawGeometry(metal,null,Geometry.Parse("M50,25 L69,44 63,66 50,81 37,66 31,44Z"));
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(12,27,45)),null,new Point(50,50),15,15);
            dc.DrawEllipse(accent,null,new Point(50,50),9,9);
            dc.DrawEllipse(Brushes.White,null,new Point(47,47),3,3);
        }
        var result=new DrawingImage(group);result.Freeze();return result;
    }
    internal static FrameworkElement Header(string id,string name,string? profileRoot=null)
    {
        var row=new DockPanel{Margin=new Thickness(0,0,0,8)};
        var portrait=Icon(id,name,92,profileRoot);
        row.Children.Add(portrait);
        var body=new StackPanel{Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        body.Children.Add(new TextBlock{Text=name,FontSize=25,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White});
        var actions=new WrapPanel{Margin=new Thickness(0,5,0,0)};
        var choose=new Button();
        var reset=new Button{Content=T("Par défaut","Use default"),Margin=new Thickness(6,0,0,0)};
        var folder=Folder(profileRoot);
        var path=Path.Combine(folder,id+".png");
        // Preserve the existing import action on the portrait, including keyboard access.
        var menuItem=new MenuItem();
        var menu=new ContextMenu();
        menu.Items.Add(menuItem);
        portrait.ContextMenu=menu;
        portrait.Focusable=true;
        System.Windows.Automation.AutomationProperties.SetName(portrait,name);
        menuItem.Click+=(_,_)=>choose.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Update(bool refresh=true)
        {
            bool exists=File.Exists(path);
            choose.Content=exists?T("Changer l’image","Change image"):T("Ajouter une image","Add image");
            reset.Visibility=exists?Visibility.Visible:Visibility.Collapsed;
            if(refresh)
            {
                var next=Icon(id,name,92,profileRoot);
                portrait.Source=next.Source;
                portrait.ToolTip=next.ToolTip;
            }
            menuItem.Header=choose.Content;
            // A DrawingImage signals a missing or unreadable bundled portrait.
            actions.Visibility=exists || portrait.Source is DrawingImage
                ? Visibility.Visible : Visibility.Collapsed;
            if(actions.Visibility==Visibility.Collapsed)
                portrait.ToolTip=name+T(" · Clic droit pour personnaliser"," · Right-click to customize");
        }
        void Error()=>MessageBox.Show(T("Impossible de modifier l’image. Vérifie les droits du dossier et le format du fichier (PNG ou JPEG, 12 Mo et 4096 pixels par côté maximum).","Cannot change image. Check folder permissions and file format (PNG or JPEG, max 12 MB and 4096 pixels per side)."),name);
        choose.Click+=(_,_)=>{
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="PNG, JPEG|*.png;*.jpg;*.jpeg",Title=name};
            if(dialog.ShowDialog(Window.GetWindow(row))!=true)return;
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(Read(dialog.FileName)));
                Directory.CreateDirectory(folder);
                using(var output=File.Create(temp)) png.Save(output);
                File.Move(temp,path,true);Update();
            } catch(Exception ex) when(Recoverable(ex)){Error();}
            finally {try{File.Delete(temp);}catch(Exception ex) when(Recoverable(ex)){}}
        };
        reset.Click+=(_,_)=>{
            if(MessageBox.Show(T("Retirer l’image personnalisée de ","Remove custom image for ")+name+" ?",name,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{File.Delete(path);Update();}catch(Exception ex) when(Recoverable(ex)){Error();}
        };
        actions.Children.Add(choose);actions.Children.Add(reset);body.Children.Add(actions);
        row.Children.Add(body);Update(false);return row;
    }
}
