using static PioneerPlanner.Services.GameConstants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

public static class MagRecipeValidator
{
    public static MagPlanner.Result Replay(MagRecipe recipe, JsonElement catalog, JsonElement tables)
    {
        if (recipe.FinalStats is null || recipe.FinalStats.Length != 4 ||
            recipe.FinalStats.Any(x => x < 0 || x > MaxMagLevel) || recipe.FinalStats[0] < InitialMagLevel ||
            recipe.FinalStats.Sum() is not (RareEvolutionLevel or MaxMagLevel) || recipe.PhotonBlasts is null ||
            recipe.PhotonBlasts.Length > MaxPhotonBlasts || recipe.PhotonBlasts.Distinct().Count() != recipe.PhotonBlasts.Length ||
            recipe.PhotonBlasts.Any(x => x < 0 || x >= GameConstants.PhotonBlastNames.Length) || recipe.Steps is null)
            throw new ArgumentException("Invalid recipe metadata");
        int Param(int form, string key) => catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        var state = new MagSimulator { Stats = GameConstants.InitialMagStats(), Synchro = GameConstants.InitialMagSynchro };
        var steps = new List<MagPlanner.Step>();
        int targetLevel = recipe.FinalStats.Sum();
        foreach (var step in recipe.Steps)
        {
            if (step is null || step.Quantity < 1 || step.Quantity > 10000 || step.ClassIndex < 0 || step.ClassIndex >= GameConstants.Classes.Length || step.Section < 0 || step.Section >= GameConstants.Sections.Length)
                throw new ArgumentException("Invalid recipe step");
            var feeder = new MagPlanner.Character(step.ClassIndex, step.Section);
            for (int i = 0; i < step.Quantity; i++)
            {
                if (steps.Count >= 10000) throw new ArgumentException("Recipe exceeds target or safety limit");
                var table = tables[Param(state.Form, "FeedTable")];
                if (step.Food < 0 || step.Food >= table.GetArrayLength()) throw new ArgumentException("Invalid food index");
                state.Feed(table[step.Food], step.ClassIndex / 4, step.Section, step.ClassIndex % 2 == 1, f => Param(f, "PhotonBlast"));
                if (state.Level > targetLevel) throw new ArgumentException("Recipe exceeds target");
                steps.Add(new MagPlanner.Step(step.Food, state.Copy(), feeder));
            }
        }
        bool valid = state.Form == recipe.TargetForm && state.Stats.Select(x => x / StatScale).SequenceEqual(recipe.FinalStats) && state.PB.SequenceEqual(recipe.PhotonBlasts);
        return new MagPlanner.Result(valid, valid ? steps.ToArray() : Array.Empty<MagPlanner.Step>(), steps.Count);
    }
}
