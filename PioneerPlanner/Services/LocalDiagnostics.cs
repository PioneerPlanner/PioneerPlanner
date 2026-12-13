using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Session-only, bounded history. Never serialize a Character, exception message,
// stack trace, file path, environment user name, or arbitrary UI text.
internal static class LocalDiagnostics
{
    internal const int Limit = 20;
    internal const string Milestone = "V22.4.1";
    internal sealed record Entry(string Module, string Outcome, string Text);
    private static readonly List<Entry> History = new();
    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    internal static Entry[] Snapshot(string? module = null)
    {
        lock (Gate) return History.Where(e => module == null || e.Module == module).Reverse().ToArray();
    }
    internal static void Clear() { lock (Gate) History.Clear(); }
    private static string Known(string? value, string[] allowed) => value != null && allowed.Contains(value) ? value : "unknown";
    private static string Index(int value, string[] allowed) => value >= 0 && value < allowed.Length ? allowed[value] : "unknown";
    private static string Unit(string? id) => id == null ? "auto" : id.Length == 0 ? "free" :
        id.Length == 6 && id.StartsWith("0103", StringComparison.Ordinal) && id.All(Uri.IsHexDigit) ? id : "unknown";
    private static int[] Mats(MaterialAllocation a) => new[] { a.Power, a.Defense, a.Mind, a.Evade, a.Luck, a.HP, a.TP };
    private static int[] Mag(OptimizerMag m) => new[] { m.Def, m.Pow, m.Dex, m.Mind };
    private static object? Error(Exception? ex) => ex == null ? null : new { type = ex.GetType().Name, hresult = ex.HResult };
    private static string Outcome(string value) => value is "success" or "cancelled" or "no_exact_route" or "error" ? value : "unknown";
    private static Entry Build(string module, string outcome, object input, object? result, Exception? ex)
    {
        var assembly = typeof(LocalDiagnostics).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? assembly.GetName().Version?.ToString();
        var status = Outcome(outcome);
        var text = JsonSerializer.Serialize(new {
            schemaVersion = 1, application = "PioneerPlanner", version, milestone = Milestone,
            osVersion = Environment.OSVersion.Version.ToString(), architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            module, outcome = status, input, result, error = Error(ex)
        }, Options);
        return new(module, status, text);
    }
    internal static Entry Optimizer(OptimizerConstraints c, string[] priorities, string outcome, OptimizerBuild? result = null, Exception? ex = null)
    {
        var p = c.Request.Profile;
        return Build("optimizer", outcome, new {
            characterClass = Known(p.ClassName, GameConstants.Classes), sectionId = Known(p.SectionId, GameConstants.Sections),
            currentLevel = p.Level, targetLevel = c.Request.TargetLevel, mode = c.Mode.ToString(),
            materialOrder = "POW/DEF/MIND/EVP/LCK/HP/TP", magOrder = "DEF/POW/DEX/MIND",
            consumedMaterials = new[] { p.PowerMaterials,p.DefenseMaterials,p.MindMaterials,p.EvadeMaterials,p.LuckMaterials,p.HpMaterials,p.TpMaterials },
            requestedMaterials = Mats(c.Additional), currentMag = new[] { p.MagDef,p.MagPow,p.MagDex,p.MagMind },
            currentUnits = p.UnitIds.Select(Unit).ToArray(), keepMag = c.KeepMag,
            unitSlots = c.UnitSlots.Select(Unit).ToArray(), requiredMagForm = c.RequiredMagForm,
            priorities = priorities.Select(s => Known(s, OptimizerSearch.Stats)).ToArray()
        }, result == null ? null : new {
            additionalMaterials = Mats(result.Additional), mag = Mag(result.Mag), units = result.UnitSlots.Select(Unit).ToArray(),
            result.RequiredMagForm, result.Capped, result.AvailableCaps, result.CandidatesChecked
        }, ex);
    }
    internal static Entry Planner(int form, bool free, bool manual, bool extend, int orientation, int[] goal, int[] wanted,
        int ownerClass, int section, bool transfers, bool preferPrimary, int[]? allowed, int mode, string outcome,
        MagPlanner.Result? result = null, Exception? ex = null)
    {
        var last = result?.Steps.LastOrDefault()?.State;
        return Build("mag_planner", outcome, new {
            targetForm = free ? (int?)null : form, free, manual, extend, orientation,
            magOrder = "DEF/POW/DEX/MIND", targetStats = free || manual ? goal.ToArray() : null,
            photonBlasts = wanted.ToArray(), ownerClass = Index(ownerClass, GameConstants.Classes), sectionId = Index(section, GameConstants.Sections),
            transfers, preferPrimary, allowedFoods = allowed?.ToArray(), searchMode = mode
        }, result == null ? null : new {
            result.Found, result.Examined, feeds = result.Steps.Length,
            lastForm = last?.Form, lastStats = last?.Stats.Select(v => v / GameConstants.StatScale).ToArray(),
            lastPhotonBlasts = last?.PB.ToArray()
        }, ex);
    }
    // Diagnostics are best effort and must never affect the calculation or UI outcome.
    internal static void Record(Func<Entry> create)
    {
        try
        {
            var entry = create();
            lock (Gate) { History.Add(entry); if (History.Count > Limit) History.RemoveAt(0); }
        }
        catch (Exception) { }
    }
}
