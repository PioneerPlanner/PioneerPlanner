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
            result.Recipes.Any(r => r is null || string.IsNullOrWhiteSpace(r.Id)) ||
            result.Recipes.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count() != result.Recipes.Length)
            throw new InvalidDataException("Invalid recipe catalog");
        return result;
    }
}
