using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PioneerPlanner.Services;

internal sealed partial class EncyclopediaBrowser
{
    internal static bool IsMagCellItem(EncyclopediaItem item) => item.Category == "tool" &&
        MagCells.Rules.Any(r => r.ItemId == item.Id);

    // Present the existing simulator rules, not a second evolution algorithm.
    // Availability and equipment restrictions are outside those rules.
    private void AddMagCellFacts(List<ItemFact> facts, EncyclopediaItem item)
    {
        string F(string key, params object[] args) => string.Format(
            CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US"), T(key), args);
        string Name(int form) => _catalog.Find($"02{form:X2}") is { Placeholder: false } mag
            ? mag.Name(_french).Trim() : Unknown;
        void Add(string key, string value, string? color = null) => facts.Add(new(T(key), value, color));
        foreach (var rule in MagCells.Rules.Where(r => r.ItemId == item.Id))
        {
            // Resolve every Section ID using the same function as the simulator.
            var results = GameConstants.Sections.Select((section, index) => (section, target: MagCells.Target(rule, index)))
                .GroupBy(x => x.target).ToArray();
            foreach (var result in results)
            {
                string name = Name(result.Key);
                facts.Add(LinkedCombination("CellFact.Result", $"02{result.Key:X2}", stat: name == Unknown ? null : "Positive"));
                if (results.Length > 1)
                    Add("CellFact.Sections", string.Join(", ", result.Select(x => x.section)));
            }
            var conditions = new List<string>();
            if (rule.RequiredForm >= 0) conditions.Add(F("Cell.RequiredForm", Name(rule.RequiredForm)));
            if (rule.NormalOnly) conditions.Add(T("Cell.Normal"));
            if (rule.ThirdFormOnly) conditions.Add(T("Cell.Third"));
            if (rule.MinMagLevel > 0) conditions.Add(F("Cell.MagLevel", rule.MinMagLevel));
            if (rule.MinOwnerLevel > 0) conditions.Add(F("Cell.MinOwnerLevel", rule.MinOwnerLevel));
            if (rule.MinIQ > 0) conditions.Add(F("CellFact.IQ", rule.MinIQ));
            if (rule.MinSync > 0) conditions.Add(F("CellFact.Sync", rule.MinSync));
            if (rule.StatCount > 0) conditions.Add(F("CellFact.Stats", rule.StatCount, rule.StatThreshold));
            if (conditions.Count > 0) Add("CellFact.Requirements", string.Join("\n", conditions));
        }
        Add("CellFact.Availability", T("CellFact.AvailabilityNote"));
    }
}
