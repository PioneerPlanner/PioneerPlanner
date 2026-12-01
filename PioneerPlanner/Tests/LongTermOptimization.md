# V16.7.1 — Long-term optimization

- Default: optimize at level 200; the selected level is a theoretical view.
- Optional short-term checkbox: optimize at the selected level. The slider can still preview level 200 and show redundant proposed materials with identical equipment.
- Existing materials remain locked. Neither viewing nor comparison writes character saves.
- Comparison still requires identical starting profile and optimization horizon; its own slider changes the display only.
- Preview assumes all recommended materials, final Mag and units are already available, not an actual acquisition timetable.
- Validate HUmar blank level 1, view level 100, Standard; optimize, move slider to 200; verify unchanged materials/Mag/units and six caps at 200. Enable short term and reoptimize level 100; inspect projected waste. Compare two long-term builds at multiple levels. Check saved character level 100+, rare Mag and locked Mag, FR/EN.
- Run Tests/Run-Regression.cmd: expected 28 groups passed.
- No .NET/WPF runtime available in patch creation environment; compile and execute on Windows.
