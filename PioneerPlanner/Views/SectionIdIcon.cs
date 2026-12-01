using System;
using System.Windows;
using System.Windows.Media;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

/// <summary>Scalable, simplified fan-made renditions of the ten PSO Section ID insignia.
/// No bitmap files, external requests or changes to the saved identifiers are needed.</summary>
public sealed class SectionIdIcon : FrameworkElement
{
    public static readonly DependencyProperty SectionIdProperty = DependencyProperty.Register(
        nameof(SectionId), typeof(string), typeof(SectionIdIcon),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public string SectionId
    {
        get => (string)GetValue(SectionIdProperty);
        set => SetValue(SectionIdProperty, value);
    }

    private static int IndexOf(string? id) => Array.FindIndex(GameConstants.Sections,
        section => string.Equals(section, id, StringComparison.OrdinalIgnoreCase));

    public static Brush ColorFor(string? id)
    {
        int index = IndexOf(id);
        return index < 0 ? Brushes.LightSlateGray :
            (Brush)new BrushConverter().ConvertFromString(GameConstants.SectionColors[index])!;
    }

    // Keep string items and indices intact for the existing MAG simulator and recipes.
    internal static DataTemplate StringTemplate()
    {
        var row = new FrameworkElementFactory(typeof(System.Windows.Controls.StackPanel));
        row.SetValue(System.Windows.Controls.StackPanel.OrientationProperty, System.Windows.Controls.Orientation.Horizontal);
        var icon = new FrameworkElementFactory(typeof(SectionIdIcon));
        icon.SetBinding(SectionIdProperty, new System.Windows.Data.Binding("."));
        icon.SetValue(WidthProperty, 18.0); icon.SetValue(HeightProperty, 18.0);
        icon.SetValue(MarginProperty, new Thickness(0,0,6,0));
        icon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        row.AppendChild(icon);
        var text = new FrameworkElementFactory(typeof(System.Windows.Controls.TextBlock), "SectionName");
        text.SetBinding(System.Windows.Controls.TextBlock.TextProperty, new System.Windows.Data.Binding("."));
        text.SetValue(System.Windows.Controls.TextBlock.ForegroundProperty, Brushes.White);
        text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        row.AppendChild(text);
        var template = new DataTemplate(typeof(string)) { VisualTree = row };
        foreach (var id in GameConstants.Sections)
        {
            var trigger = new DataTrigger { Binding = new System.Windows.Data.Binding("."), Value = id };
            trigger.Setters.Add(new Setter(System.Windows.Controls.TextBlock.ForegroundProperty, ColorFor(id), "SectionName"));
            template.Triggers.Add(trigger);
        }
        return template;
    }

    internal static System.Windows.Controls.StackPanel Badge(string id, double size = 17)
    {
        var row = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        row.Children.Add(new SectionIdIcon { SectionId = id, Width = size, Height = size, Margin = new Thickness(0,0,5,0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new System.Windows.Controls.TextBlock { Text = id, Foreground = ColorFor(id), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        int index = IndexOf(SectionId);
        double size = Math.Min(ActualWidth, ActualHeight);
        if (index < 0 || size <= 0) return;
        Brush color = ColorFor(SectionId);
        Brush ink = Brushes.Black;
        var line = new Pen(ink, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.PushTransform(new TranslateTransform((ActualWidth-size)/2, (ActualHeight-size)/2));
        dc.PushTransform(new ScaleTransform(size/32, size/32));
        dc.DrawEllipse(color, null, new Point(16,16), 15.5, 15.5);
        dc.DrawEllipse(null, new Pen(ink, 1.6), new Point(16,16), 12.6, 12.6);
        void Fill(string path, Brush? brush = null) => dc.DrawGeometry(brush ?? ink, null, Geometry.Parse(path));
        void Stroke(string path) => dc.DrawGeometry(null, line, Geometry.Parse(path));
        void Dot(double x, double y, double radius, Brush? brush = null) => dc.DrawEllipse(brush ?? ink, null, new Point(x,y), radius,radius);
        switch (index)
        {
            case 0: // Viridia: circular crown and layered crescents
                Dot(16,10,5.6); Dot(16,10,3.2,color);
                Stroke("M 6,13 C 4,25 28,25 26,13 M 9,13 C 8,22 24,22 23,13");
                Fill("M 12,13 L 16,18 L 20,13 L 19,19 L 13,19 Z");
                break;
            case 1: // Greennill: diagonal flowing bands
                Fill("M 7,7 C 10,4 15,3 19,6 L 25,15 L 21,18 Z M 4,13 L 8,10 L 17,24 L 13,28 Z M 12,6 L 16,4 L 23,13 L 20,15 Z");
                Stroke("M 6,22 Q 16,19 24,11 M 11,27 Q 20,25 27,19");
                Dot(9,20,2.4,color);
                break;
            case 2: // Skyly: spiral eye and pointed lower wing
                Fill("M 23,5 C 7,1 3,14 8,21 C 13,27 25,23 26,12 L 21,16 C 17,21 10,18 11,12 C 12,8 16,6 23,5 Z M 23,17 L 29,17 L 23,26 L 18,28 Z");
                Dot(16,11,4.2); Dot(16,11,2.5,color);
                break;
            case 3: // Bluefull: upright flame
                Fill("M 16,5 C 6,8 5,18 11,25 C 9,18 10,14 15,12 C 10,20 14,25 16,28 C 21,23 22,16 17,13 C 22,13 25,19 22,24 C 30,16 23,7 16,5 Z");
                break;
            case 4: // Purplenum: three petals
                Fill("M 16,28 C 16,19 13,14 6,13 C 3,21 10,26 16,28 Z M 16,28 C 16,19 19,14 26,13 C 29,21 22,26 16,28 Z M 16,5 C 9,10 10,15 16,19 C 22,15 23,10 16,5 Z");
                break;
            case 5: // Pinkal: scalloped flower
                for (int j=0;j<8;j++)
                {
                    double angle = j*Math.PI/4;
                    Dot(16+9*Math.Cos(angle),16+9*Math.Sin(angle),4);
                }
                Dot(16,16,6,color); Dot(16,16,2.4);
                break;
            case 6: // Redria: pointed crown and concentric lower arches
                Fill("M 16,4 L 26,13 L 20,12 L 16,9 L 12,12 L 6,13 Z M 16,13 L 22,20 L 18,18 L 16,16 L 14,18 L 10,20 Z");
                Stroke("M 6,25 Q 16,9 26,25 M 10,28 Q 16,17 22,28");
                break;
            case 7: // Oran: head and bifurcated base
                Dot(16,10,4.3); Dot(16,10,2.3,color);
                Fill("M 7,8 L 11,13 L 14,16 L 11,27 L 5,22 L 9,16 Z M 25,8 L 21,13 L 18,16 L 21,27 L 27,22 L 23,16 Z M 16,18 L 12,28 L 20,28 Z");
                Stroke("M 10,7 Q 16,18 22,7");
                break;
            case 8: // Yellowboze: split disc
                Fill("M 6,14 A 10,10 0 0 1 26,14 Z M 6,18 A 10,10 0 0 0 26,18 Z");
                Dot(16,10,2.2,color); Dot(16,22,2.2,color);
                break;
            case 9: // Whitill: branching crest
                Dot(16,16,10.6);
                Fill("M 15,5 L 17,5 L 17,15 L 22,21 L 21,25 L 16,20 L 11,25 L 10,21 L 15,15 Z M 5,13 L 9,17 L 13,18 L 10,21 L 5,18 Z M 27,13 L 23,17 L 19,18 L 22,21 L 27,18 Z",color);
                break;
        }
        dc.Pop(); dc.Pop();
    }
}
