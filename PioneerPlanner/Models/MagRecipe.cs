namespace PioneerPlanner.Models;

public sealed record MagRecipeStep(int Food, int Quantity, int ClassIndex, int Section);
public sealed record MagRecipe(string Id, int TargetForm, int[] FinalStats, int[] PhotonBlasts,
    MagRecipeStep[] Steps);
public sealed record MagRecipeCatalog(int SchemaVersion, MagRecipe[] Recipes);
