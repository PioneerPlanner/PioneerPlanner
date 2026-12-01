using PioneerPlanner.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PioneerPlanner.Views;

internal static class MagFeedingTable
{
    private static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    internal static Grid Create(bool quantities)
    {
        var grid = new Grid { Margin = new Thickness(0,4,0,14) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(quantities ? 2.6 : 2, GridUnitType.Star) });
        if (quantities) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });
        for (int i=0;i<GameConstants.FeedingKeys.Length;i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i=0;i<GameConstants.FoodIds.Length+1;i++) grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        return grid;
    }
    internal static TextBlock Text(string text,int column,int value=0) => new TextBlock
    {
        Text=text, FontSize=12, Margin=new Thickness(5,3,5,3), VerticalAlignment=VerticalAlignment.Center,
        TextAlignment=column==0?TextAlignment.Left:TextAlignment.Center,
        Foreground=value<0?B("#FF8585"):value>0?B("#65E0B1"):Brushes.White
    };
    internal static void Cell(Grid grid,int row,int column,UIElement child)
    {
        var box=new Border { Background=B(row%2==0?"#142234":"#101C2C"), Child=child };
        Grid.SetRow(box,row); Grid.SetColumn(box,column); grid.Children.Add(box);
    }
    internal static void Header(Grid grid,string item,bool quantities,string quantity="")
    {
        Cell(grid,0,0,Text(item,0)); int col=1;
        if(quantities) { Cell(grid,0,col,Text(quantity,col)); col++; }
        string[] labels = GameConstants.FeedingKeys;
        string[] colors = GameConstants.FeedingColors;
        for(int i=0;i<labels.Length;i++,col++) { var text=Text(labels[i],col); text.Foreground=B(colors[i]); Cell(grid,0,col,text); }
    }
}
