using System;
using System.IO;
using System.Linq;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void DropAcquisitionTests(string data)
    {
        var catalog = EncyclopediaCatalog.Load(Path.Combine(data, "items_catalog.json"));
        Run("Drops: audited boss acquisition qualifications shared by both indexes", () =>
        {
            var all = catalog.All.SelectMany(i => catalog.Drops.ForItem(i.Id)).ToArray();
            Check(all.Length == 5549 && all.Distinct().Count() == 5549, "Player references changed");
            var uncertain = all.Where(r => r.IsAcquisitionUnconfirmed).ToArray();
            Check(uncertain.Length == 30, "Expected 30 unconfirmed boss references");
            foreach (var expected in new[] { ("010227", 8), ("010231", 6), ("010232", 6), ("030E01", 10) })
                Check(uncertain.Count(r => r.ItemId == expected.Item1) == expected.Item2, "Wrong flagged item count: " + expected.Item1);
            foreach (var r in uncertain)
            {
                var reverse = catalog.Drops.ForEnemy(r.SourceId, r.Episode, r.Difficulty).Single(x => x == r);
                Check(reverse.IsAcquisitionUnconfirmed && reverse.AcquisitionWarning == r.AcquisitionWarning, "Reverse qualification mismatch");
                Check(r.DisplayRateNote.Contains(r.AcquisitionWarning) && r.DisplayRateNote.Contains(r.Fraction), "Tooltip qualification or raw fraction missing");
            }
            Check(all.Count(r => r.LocalDar.HasValue) == 3570, "Resolved DAR coverage changed");
            Check(catalog.Drops.ForItem("004500").All(r => !r.IsAcquisitionUnconfirmed && r.AcquisitionWarning == "" && r.Fraction == "1/2"), "Unrelated drop incorrectly flagged");
            var witness = uncertain[0];
            Check(!(witness with { SourceId = "BOOMA" }).IsAcquisitionUnconfirmed && !(witness with { ItemId = "004500" }).IsAcquisitionUnconfirmed, "Qualification leaked to other sources/items");
        });
        Run("Drops: qualification survives filtering and pagination with bilingual labels", () =>
        {
            foreach (string id in new[] { "010227", "010231", "010232", "030E01" })
            {
                var rows = DropPresentation.Filter(catalog.Drops.ForItem(id));
                var paged = Enumerable.Range(0, DropPresentation.PageCount(rows.Length))
                    .SelectMany(p => DropPresentation.Page(rows, p)).SelectMany(g => g.Rows).ToArray();
                Check(paged.SequenceEqual(rows), "Pagination changed qualified rows");
                foreach (var row in rows.Where(r => r.IsAcquisitionUnconfirmed))
                    Check(DropPresentation.Filter(rows, row.Episode, row.Difficulty, row.SectionId).Contains(row), "Filtering removed qualified row");
            }
            foreach (string key in new[] { "Drops.AcquisitionUnconfirmed", "Drops.UnconfirmedSummary", "Drops.Note", "Enemies.Drops.Title" })
                Check(Loc.T(key, true) != key && Loc.T(key, false) != key && Loc.T(key, true) != Loc.T(key, false), "Missing qualification translation: " + key);
            Check(Loc.T("Drops.UnconfirmedSummary", true).Contains("{0}") && Loc.T("Drops.UnconfirmedSummary", false).Contains("{0}"), "Summary count placeholder missing");
        });
    }
}
