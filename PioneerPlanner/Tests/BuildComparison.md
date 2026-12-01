# V16.7 — Build comparison

Temporary comparison only; persistent build saving/export is deferred to V16.8.

1. In the optimizer, select a character and target level, optimize and click Add to comparison.
2. Change profile, units, priorities or Mag constraints (keep the same starting character and target level), optimize again and add the result.
3. Click Compare in the footer. Up to four immutable snapshots are shown side by side. Remove individual builds or clear the collection to compare a different character.
4. Check the eight stats, common material reserve, additional HP/TP materials, final Mag, units and conditional cap milestones. Open the Mag planner from each build; the shape, exact allocation and feeder are taken from that build, not the current optimizer form.
5. Close the comparison window and verify that the collection is retained. Close the optimizer itself and verify it is cleared. No character saves are modified.

Existing Standard / Max Stats / Custom profiles remain unchanged. For a build without stat units, use Custom with free slots or support units. Material saving remains the existing search tie-breaker, not an additional search objective. No global optimum is guaranteed. No automatic multi-profile batch calculation is introduced in this version.

Run Tests/Run-Regression.cmd. Expected: 27 groups passed, 0 failed. WPF visual checks and C# execution must be performed on Windows.
