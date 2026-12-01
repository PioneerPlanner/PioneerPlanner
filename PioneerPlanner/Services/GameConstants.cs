using System.Linq;

namespace PioneerPlanner.Services;

/// <summary>Shared PSO identifiers and MAG limits. Array order is part of the save and recipe formats.</summary>
internal static class GameConstants
{
    internal static readonly string[] Classes =
    {
        "HUmar", "HUnewearl", "HUcast", "HUcaseal",
        "RAmar", "RAmarl", "RAcast", "RAcaseal",
        "FOmar", "FOmarl", "FOnewm", "FOnewearl"
    };
    internal static readonly string[] Sections =
    {
        "Viridia", "Greennill", "Skyly", "Bluefull", "Purplenum",
        "Pinkal", "Redria", "Oran", "Yellowboze", "Whitill"
    };
    internal static readonly string[] SectionColors =
    {
        "#35CBA1", "#83CF52", "#65CBFF", "#688EFF", "#B48AFF",
        "#F18CC9", "#FF6464", "#FFA34F", "#F3D54E", "#F0F4FA"
    };
    internal static readonly string[] PhotonBlastNames =
    {
        "Farlla", "Estlla", "Golla", "Pilla", "Leilla", "Mylla & Youlla"
    };
    internal static readonly string[] PhotonBlastSymbols = { "✦", "≈", "ϟ", "✧", "+", "∞" };
    internal static readonly string[] PhotonBlastColors = { "#F87171", "#60A5FA", "#FBBF24", "#B49AFA", "#65E0B1", "#54D5EC" };
    internal static readonly string[] FoodIds =
    {
        "030000", "030001", "030002", "030100", "030101", "030102",
        "030600", "030601", "030300", "030400", "030500"
    };
    internal static readonly int[] FoodPrices = { 50, 300, 2000, 100, 500, 3600, 60, 60, 300, 500, 5000 };
    internal static readonly string[] StatKeys = { "DEF", "POW", "DEX", "MIND" };
    internal static readonly string[] StatColors = { "#60A5FA", "#F87171", "#FBBF24", "#B49AFA" };
    internal static readonly string[] FeedingKeys = StatKeys.Concat(new[] { "IQ", "Synchro" }).ToArray();
    internal static readonly string[] FeedingColors = StatColors.Concat(new[] { "#FFFFFF", "#FFFFFF" }).ToArray();

    internal const int InitialMagLevel = 5;
    internal const int FirstEvolutionLevel = 10;
    internal const int SecondEvolutionLevel = 35;
    internal const int ThirdEvolutionLevel = 50;
    internal const int RareEvolutionLevel = 100;
    internal const int MaxMagLevel = 200;
    internal const int EvolutionInterval = 5;
    internal const int MaxMagIQ = 200;
    internal const int MaxMagSynchro = 120;
    internal const int InitialMagSynchro = 20;
    internal const int MaxPhotonBlasts = 3;
    internal const int FirstRareForm = 57;
    internal const int LastRareForm = 65;
    internal const int StatScale = 100;
    internal static readonly int[] EvolutionMilestones = { FirstEvolutionLevel, SecondEvolutionLevel, ThirdEvolutionLevel, RareEvolutionLevel };
    internal static int[] InitialMagStats() => new[] { InitialMagLevel * StatScale, 0, 0, 0 };
}
