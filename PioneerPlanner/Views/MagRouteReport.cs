using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

using PioneerPlanner.Localization;

namespace PioneerPlanner.Views;

/// <summary>Shared content for the clipboard, TXT export and printable route.</summary>
internal sealed class MagRouteReport
{
    private sealed record Entry(bool IsStep, string Title, string Detail, string[] Checkpoints);
    private readonly List<string> summary = new();
    private readonly List<string> shopping = new();
    private readonly List<Entry> entries = new();
    private readonly bool french;
    public string MagName { get; }
    public int Level { get; }

    public MagRouteReport(string magName, int level, bool french)
    {
        MagName = magName;
        Level = level;
        this.french = french;
        summary.Add(Loc.T("Mag.TransferModelNotice", french));
        summary.Add(string.Format(Loc.T("Mag.StartSyncModelNotice", french), PioneerPlanner.Services.GameConstants.InitialMagSynchro));
    }
    public string FileName => "PioneerPlanner-" + string.Concat(MagName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + "-Lv" + Level + ".txt";
    public void AddSummary(string text) => summary.Add(text);
    public void AddShopping(string text) => shopping.Add(text);
    public void AddNotice(string text) => entries.Add(new Entry(false, text, "", Array.Empty<string>()));
    public void AddStep(string title, string detail, IEnumerable<string>? checkpoints = null) =>
        entries.Add(new Entry(true, title, detail, checkpoints?.ToArray() ?? Array.Empty<string>()));
    public string ToText()
    {
        var text = new StringBuilder();
        text.AppendLine("PIONEER PLANNER — PHANTASY STAR ONLINE EPISODE I & II");
        text.AppendLine(MagName + " — Lv " + Level);
        text.AppendLine(new string('=', 56));
        text.AppendLine(Loc.T("Mag.SUMMARY", french));
        foreach (var line in summary) text.AppendLine(line);
        text.AppendLine();
        text.AppendLine(Loc.T("Mag.SHOPPINGLIST", french));
        foreach (var item in shopping) text.AppendLine("[ ] " + item);
        text.AppendLine();
        text.AppendLine(Loc.T("Mag.ROUTESTEPS", french));
        foreach (var entry in entries)
        {
            if (entry.IsStep)
            {
                text.AppendLine("[ ] " + entry.Title);
                text.AppendLine("    " + entry.Detail);
                foreach (var point in entry.Checkpoints) text.AppendLine("      - " + point);
            }
            else
            {
                text.AppendLine();
                text.AppendLine(entry.Title);
            }
        }
        return text.ToString();
    }
    public FlowDocument CreatePrintDocument(double width, double height)
    {
        // Independent of the dark application theme; the printer supplies page dimensions.
        if (!double.IsFinite(width) || width < 100) width = 794;
        if (!double.IsFinite(height) || height < 100) height = 1123;
        var doc = new FlowDocument
        {
            Foreground = Brushes.Black, Background = Brushes.White,
            FontFamily = new FontFamily("Segoe UI"), FontSize = 11,
            PagePadding = new Thickness(32), ColumnWidth = double.PositiveInfinity,
            PageWidth = width, PageHeight = height
        };
        void Heading(string value, double size = 13)
        {
            doc.Blocks.Add(new Paragraph(new Run(value))
            {
                FontSize = size, FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black, KeepWithNext = true,
                Margin = new Thickness(0, 12, 0, 5)
            });
        }
        void Line(string value, bool bold = false, bool keepNext = false)
        {
            doc.Blocks.Add(new Paragraph(new Run(value))
            {
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                Margin = new Thickness(0, 2, 0, 3), KeepTogether = true,
                KeepWithNext = keepNext
            });
        }
        Heading("PIONEER PLANNER", 19);
        Line("PHANTASY STAR ONLINE • EPISODE I & II", false, true);
        Heading(MagName + " — Lv " + Level, 17);
        Heading(Loc.T("Mag.Summary", french));
        foreach (var line in summary) Line(line);
        Heading(Loc.T("Mag.ShoppingList", french));
        foreach (var item in shopping) Line("[ ] " + item);
        Heading(Loc.T("Mag.RouteSteps", french));
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.IsStep)
            {
                var paragraph = new Paragraph
                {
                    Margin = new Thickness(0, 5, 0, 6), KeepTogether = true
                };
                paragraph.Inlines.Add(new Run("[ ] " + entry.Title) { FontWeight = FontWeights.SemiBold });
                paragraph.Inlines.Add(new LineBreak());
                paragraph.Inlines.Add(new Run(entry.Detail) { FontSize = 10.5 });
                // Let long checkpoint lists flow across pages instead of forcing the whole run onto one page.
                paragraph.KeepTogether = false;
                foreach (var point in entry.Checkpoints)
                {
                    paragraph.Inlines.Add(new LineBreak());
                    paragraph.Inlines.Add(new Run("    • " + point) { FontSize = 10.5 });
                }
                doc.Blocks.Add(paragraph);
            }
            else Line(entry.Title, true, i + 1 < entries.Count);
        }
        return doc;
    }
}
