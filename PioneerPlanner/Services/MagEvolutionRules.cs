using System;
namespace PioneerPlanner.Services;

public static class MagEvolutionRules
{
    public static readonly string[] Classes = GameConstants.Classes;
    public static readonly string[] Sections = GameConstants.Sections;
    // Existing simulator mapping, pending console verification.
    public static int Rare(int c, int id, bool female) => new[] { 57, 59, 58, 59, 58, 59, 61, 60, 61, 60, 61, 62, 65, 63, 65, 64, 65, 64 }[c*6+id%3*2+(female?1:0)];
    public static int Balance(int id, int[] a) =>
        id % 3 == 0 ? a[1] + a[3] - a[0] - a[2] :
        id % 3 == 1 ? a[1] + a[2] - a[3] - a[0] :
        a[1] + a[0] - a[3] - a[2];
    public static string Equation(int id) =>
        id % 3 == 0 ? "DEF + DEX = POW + MIND" :
        id % 3 == 1 ? "DEF + MIND = POW + DEX" :
        "DEF + POW = DEX + MIND";
}
