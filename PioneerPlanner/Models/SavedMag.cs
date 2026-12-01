using System;
using PioneerPlanner.Services;

namespace PioneerPlanner.Models;

/// <summary>Version 1 of the simulator's JSON save format.</summary>
public sealed class SavedMag
{
    public int Version { get; set; } = 1;
    public MagSimulator State { get; set; } = new();
    public MagSimulator[] Undo { get; set; } = Array.Empty<MagSimulator>();
    public string[] History { get; set; } = Array.Empty<string>();
    public int[]? BatchSizes { get; set; }
    public string[]? BatchNames { get; set; }
    public int ClassIndex { get; set; }
    public int SectionIndex { get; set; }
    public bool Exact { get; set; }
}
