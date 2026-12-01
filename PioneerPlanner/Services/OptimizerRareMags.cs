using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Restrict candidates to actual replayable level-200 Episode II recipes.
// Evolution at level 100 (or later) is checked by the existing simulator,
// not by imposing a balance equation on the final level-200 stats.
internal static class OptimizerRareMags
{
    internal static IReadOnlyList<OptimizerMag> LoadVerified(int form, bool android,
        CancellationToken token, string? dataPath = null)
    {
        if (form < GameConstants.FirstRareForm || form > GameConstants.LastRareForm)
            throw new ArgumentException("Unsupported rare Mag form.");
        token.ThrowIfCancellationRequested();
        dataPath ??= Path.Combine(AppContext.BaseDirectory, "Data");
        using var items = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataPath, "items_catalog.json")));
        using var feeding = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataPath, "items.json")));
        var catalog = items.RootElement.GetProperty("items");
        var tables = feeding.RootElement.GetProperty("MagFeedResults");
        var candidates = MagRecipeService.Load(Path.Combine(dataPath, "mag_recipes.json")).Recipes
            .Where(r => r.TargetForm == form && r.FinalStats is { Length: 4 } && r.FinalStats.Sum() == GameConstants.MaxMagLevel)
            .GroupBy(r => new OptimizerMag(r.FinalStats[0], r.FinalStats[1], r.FinalStats[2], r.FinalStats[3]))
            .Where(g => OptimizerMags.IsValid(g.Key) && (!android || g.Key.Mind == 0))
            .OrderBy(g => g.Key.Def).ThenBy(g => g.Key.Pow).ThenBy(g => g.Key.Dex).ThenBy(g => g.Key.Mind);
        var verified = new List<OptimizerMag>();
        foreach (var group in candidates)
        {
            foreach (var recipe in group.OrderBy(r => r.Id, StringComparer.Ordinal))
            {
                token.ThrowIfCancellationRequested();
                if (!MagRecipeSelection.ReplayExact(recipe, catalog, tables).Found) continue;
                verified.Add(group.Key);
                break;
            }
        }
        token.ThrowIfCancellationRequested();
        if (verified.Count == 0) throw new InvalidOperationException("No verified recipe for the requested rare Mag.");
        return verified.AsReadOnly();
    }
}
