using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

public static class MagRecipeService
{
    public static MagRecipeCatalog Load(string? path = null)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "Data", "mag_recipes.json");
        var result = JsonSerializer.Deserialize<MagRecipeCatalog>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (result is null || result.SchemaVersion != 1 || result.Recipes is null ||
            result.Recipes.Any(r => r is null || string.IsNullOrWhiteSpace(r.Id) ||
                r.FinalStats is not { Length: 4 } || r.FinalStats.Any(x => x < 0 || x > GameConstants.MaxMagLevel) ||
                r.FinalStats[0] < GameConstants.InitialMagLevel ||
                r.FinalStats.Sum() is not (GameConstants.RareEvolutionLevel or GameConstants.MaxMagLevel) ||
                r.PhotonBlasts is null || r.PhotonBlasts.Length > GameConstants.MaxPhotonBlasts ||
                r.PhotonBlasts.Any(p => (uint)p >= GameConstants.PhotonBlastNames.Length) ||
                r.PhotonBlasts.Distinct().Count() != r.PhotonBlasts.Length ||
                r.Steps is not { Length: > 0 and <= 10000 } ||
                r.Steps.Any(s => s is null || s.Quantity is < 1 or > 10000 ||
                    (uint)s.Food >= GameConstants.FoodIds.Length || (uint)s.ClassIndex >= GameConstants.Classes.Length ||
                    (uint)s.Section >= GameConstants.Sections.Length) || r.Steps.Sum(s => (long)s.Quantity) > 10000) ||
            result.Recipes.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count() != result.Recipes.Length)
            throw new InvalidDataException("Invalid recipe catalog");
        return result;
    }
}
