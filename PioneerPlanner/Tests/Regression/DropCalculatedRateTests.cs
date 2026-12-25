using System;
using System.IO;
using System.Linq;
using System.Globalization;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void DropCalculatedRateTests(string data)
    {
        Run("Drops: exact final fractions, localization and safe raw fallback", () =>
        {
            var evil = new DropReference("005100", 1, "Ultimate", "Pinkal", "BULCLAW", "13/131072", "Bulclaw", 45);
            Check(evil.CalculatedProbability == (117m, 2621440m), "Evil Curst exact fraction");
            Check(evil.FormatDisplayRate(true) == "≈ 1/22405,47" && evil.FormatDisplayRate(false) == "≈ 1/22405.47", "Evil Curst final display");
            Check(evil.RawRate == "13/131072" && evil.DisplayRateNote.Contains("117/2621440") && evil.DisplayRateNote.Contains(evil.RawRate) && evil.DisplayRateNote.Contains(evil.RateNote), "Exact tooltip lost");
            Check((evil with { Fraction = "1/2", LocalDar = 100 }).FormatDisplayRate(false) == "1/2", "DAR 100% changes rate");
            Check((evil with { LocalDar = 0 }).FormatDisplayRate(true) == "0 %", "Explicit zero DAR lost");
            foreach (int? dar in new int?[] { null, -1, 101 })
                Check((evil with { LocalDar = dar }).CalculatedProbability == null, "Invalid or missing DAR calculated");
            Check(DropPresentation.CalculateProbability("0/5", 45) == null, "Invalid fraction accepted");
            Check(DropPresentation.CalculateProbability("1/9223372036854775807", 1) == (1m, 922337203685477580700m), "Wide fraction overflow");
            Check(DropPresentation.FormatProbability(8, 9, false) == "≈ 1/1.13", "Half rounding incorrect");
            var box = evil with { SourceId = "Box-Ruins1" };
            var boss = evil with { SourceId = "DARK_FALZ_2", ItemId = "010227" };
            foreach (var row in new[] { box, boss, evil with { LocalDar = null } })
                Check(row.CalculatedProbability == null && row.FormatDisplayRate(true).EndsWith("(brut)") && row.FormatDisplayRate(false).EndsWith("(raw)"), "Unconfirmed row shown as final");
            foreach (string key in new[] { "Drops.RawMarker", "Drops.CalculatedFraction" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing rate translation");
        });
        Run("Drops: all calculated references preserve exact raw identity and reverse links", () =>
        {
            var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
            var all = catalog.All.SelectMany(i => catalog.Drops.ForItem(i.Id)).ToArray();
            Check(all.Length == 5549 && all.Count(r => r.CalculatedProbability.HasValue) == 3570, "Final coverage changed");
            foreach (var r in all)
            {
                if (r.CalculatedProbability is { } p)
                {
                    var parts = r.RawRate.Split('/');
                    decimal a = decimal.Parse(parts[0], CultureInfo.InvariantCulture), b = decimal.Parse(parts[1], CultureInfo.InvariantCulture);
                    Check(r.IsEnemySource && !r.IsAcquisitionUnconfirmed && r.LocalDar.HasValue, "Invalid final calculation context");
                    Check(p.Numerator * b * 100 == p.Denominator * a * r.LocalDar.GetValueOrDefault(), "Calculated fraction differs from raw × DAR");
                    Check(catalog.Drops.ForEnemy(r.SourceId, r.Episode, r.Difficulty).Contains(r), "Reverse reference lost");
                    Check(!r.FormatDisplayRate(true).Contains("(brut)") && !r.FormatDisplayRate(false).Contains("(raw)"), "Calculated row marked raw");
                }
                else Check(r.FormatDisplayRate(true).EndsWith("(brut)") && r.FormatDisplayRate(false).EndsWith("(raw)"), "Unknown row not marked raw");
            }
        });
    }
}
