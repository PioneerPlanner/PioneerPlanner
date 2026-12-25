using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Localization;

namespace PioneerPlanner.Services;

// Persist inputs and allocations, never cached projections or mutable character records.
internal static class OptimizerBuildFiles
{
    private const int Version = 1;
    internal sealed record FileModel(int SchemaVersion, OptimizerConstraints Constraints,
        MaterialAllocation Additional, OptimizerMag Mag, string?[] UnitSlots,
        string[] Priorities, int CandidatesChecked);
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, AllowDuplicateProperties = false };
    internal static string Serialize(ComparedBuild entry) => JsonSerializer.Serialize(new FileModel(Version,
        entry.Constraints, entry.Build.Additional, entry.Build.Mag, entry.Build.UnitSlots.ToArray(),
        entry.Priorities.ToArray(), entry.Build.CandidatesChecked), Options);

    internal static ComparedBuild Deserialize(string json, JsonElement classes, IReadOnlyDictionary<string, OptimizerUnit> units, string? dataPath = null)
    {
        if (json.Length > 256_000) throw new InvalidDataException("Build file too large.");
        var f = JsonSerializer.Deserialize<FileModel>(json, Options);
        if (f is null || f.SchemaVersion != Version || f.Constraints is null || f.Constraints.Request?.Profile is null ||
            f.Additional is null || f.Mag is null || f.UnitSlots is null || f.Priorities is null)
            throw new InvalidDataException("Invalid or unsupported build file.");
        var c = f.Constraints;
        var p = c.Request.Profile;
        if (p.Name is null || p.UnitIds is null || p.UnitIds.Count > 4 || p.UnitIds.Any(id => id is null || (id.Length != 0 && !units.ContainsKey(id))) ||
            OptimizerSetup.Validate(c.Request) != OptimizerInputError.None || !Enum.IsDefined(c.Mode) ||
            c.Additional is null || !OptimizerMaterials.TryBudget(p,c.Additional,out _) ||
            !OptimizerMaterials.TryBudget(p,f.Additional,out _) || !OptimizerMags.IsValid(f.Mag) ||
            c.UnitSlots is null || c.UnitSlots.Count != 4 || f.UnitSlots.Length != 4 || f.CandidatesChecked < 0 ||
            f.Priorities.Any(s => !OptimizerSearch.Stats.Contains(s)) || f.Priorities.Distinct().Count() != f.Priorities.Length)
            throw new InvalidDataException("Invalid build profile or allocation.");
        if (c.KeepMag ? f.Mag != OptimizerMags.Saved(p) : OptimizerMags.Level(f.Mag) != 200)
            throw new InvalidDataException("Invalid saved Mag constraint.");
        if (!c.KeepMag && MaterialInference.IsAndroid(p.ClassName) && f.Mag.Mind != 0)
            throw new InvalidDataException("Invalid android Mag allocation.");
        if (c.RequiredMagForm is int form && (c.KeepMag || form < GameConstants.FirstRareForm || form > GameConstants.LastRareForm))
            throw new InvalidDataException("Invalid rare Mag constraint.");
        for (int i = 0; i < 4; i++)
        {
            var requested = c.UnitSlots[i]; var actual = f.UnitSlots[i];
            if (actual is null || (actual.Length != 0 && !units.ContainsKey(actual)) || (requested != null && requested != actual))
                throw new InvalidDataException("Invalid unit slot or locked unit.");
        }
        if (c.RequiredMagForm is int rareForm && !OptimizerRareMags.LoadVerified(rareForm,
            MaterialInference.IsAndroid(p.ClassName), System.Threading.CancellationToken.None, dataPath).Contains(f.Mag))
            throw new InvalidDataException("Rare Mag allocation has no verified recipe.");
        var rows = OptimizerUnits.Project(c with { Additional = f.Additional, UnitSlots = f.UnitSlots }, classes, units, f.Mag);
        var build = new OptimizerBuild(f.Additional, f.Mag, f.UnitSlots, rows,
            rows.Count(r => r.Cap > 0 && r.Effective >= r.Cap.Value), rows.Count(r => r.Cap > 0), f.CandidatesChecked, c.RequiredMagForm);
        return OptimizerComparison.Capture(c, build, f.Priorities, classes);
    }

    internal static ComparedBuild Read(string path, JsonElement classes, IReadOnlyDictionary<string, OptimizerUnit> units)
    {
        if (new FileInfo(path).Length > 256_000) throw new InvalidDataException("Build file too large.");
        return Deserialize(File.ReadAllText(path), classes, units);
    }
    internal static string Report(ComparedBuild e, JsonElement classes, IReadOnlyDictionary<string, OptimizerUnit> units)
    {
        var c = e.Constraints; var p = c.Request.Profile; var b = e.Build; var a = b.Additional;
        var s = new StringBuilder();
        s.AppendLine("PioneerPlanner — " + Loc.T("Optimizer.ResultTitle"));
        s.AppendLine(string.IsNullOrWhiteSpace(p.Name) ? "" : p.Name);
        s.AppendLine(Loc.F("Optimizer.Identity", p.ClassName,p.SectionId,c.Request.TargetLevel));
        s.AppendLine(Loc.F("Optimizer.Ready",p.Level,c.Request.TargetLevel));
        s.AppendLine(Loc.T("Optimizer.Mode") + ": " + Loc.T("Optimizer.Mode." + c.Mode));
        s.AppendLine(Loc.T("Optimizer.Priorities") + ": " + (e.Priorities.Count == 0 ? Loc.T("Compare.AllStats") : string.Join(", ",e.Priorities)));
        s.AppendLine(Loc.F("Optimizer.ResultCaps",b.Capped,b.AvailableCaps,b.CandidatesChecked));
        s.AppendLine(); s.AppendLine(Loc.T("BuildFiles.Consumed"));
        s.AppendLine(Loc.F("Optimizer.MaterialValues",p.PowerMaterials,p.DefenseMaterials,p.MindMaterials,p.EvadeMaterials,p.LuckMaterials,p.HpMaterials,p.TpMaterials));
        s.AppendLine(Loc.T("Optimizer.AdditionalTitle")); s.AppendLine(Loc.F("Optimizer.MaterialValues",a.Power,a.Defense,a.Mind,a.Evade,a.Luck,a.HP,a.TP));
        s.AppendLine(Loc.F("Optimizer.ResultBudget",e.Budget.CommonUsed,e.Budget.CommonLimit,e.Budget.CommonRemaining,e.Budget.HpRemaining,e.Budget.TpRemaining));
        string[] rare = {"Deva","Rati","Savitri","Rukmin","Pushan","Diwari","Sato","Bhima","Nidra"};
        s.AppendLine(); s.AppendLine(Loc.T("L077") + ": " + (b.RequiredMagForm is int form ? rare[form-GameConstants.FirstRareForm] : c.KeepMag ? Loc.T("Optimizer.KeepMag") : Loc.T("Compare.FreeMag")));
        s.AppendLine($"DEF {b.Mag.Def} / POW {b.Mag.Pow} / DEX {b.Mag.Dex} / MIND {b.Mag.Mind}");
        s.AppendLine(Loc.T("Optimizer.BuildUnits"));
        for (int i=0;i<4;i++) { var id=b.UnitSlots[i]; s.AppendLine($"{i+1}. " + (string.IsNullOrEmpty(id) ? Loc.T("Optimizer.FreeSlot") : units[id].Name)); }
        s.AppendLine(); var refs = CharacterVitalReferences.ForClass(classes,p.ClassName);
        s.AppendLine(string.Join("\t",new[]{"Stat",Loc.T("L070"),"Mat.","Mag",Loc.T("L071"),Loc.T("L072"),Loc.T("Character.MaxReference"),Loc.T("Optimizer.Wasted")}));
        foreach(var r in b.Rows)
        {
            if(MaterialInference.IsAndroid(p.ClassName) && (r.Stat is "MST" or "TP")) { s.AppendLine(r.Stat+"\t—"); continue; }
            string cap=r.Cap?.ToString() ?? (r.Stat=="HP" ? refs.HP+"*" : r.Stat=="TP" && refs.TP.HasValue ? refs.TP.Value+"*" : "—");
            s.AppendLine($"{r.Stat}\t{r.Natural}\t{r.ConsumedBonus+r.PlannedBonus}\t{r.MagBonus:0.#}\t{r.UnitBonus:0.#}\t{r.Effective:0.#}\t{cap}\t{r.Excess:0.#}");
        }
        if(c.Request.TargetLevel<200) s.AppendLine(Loc.F("Optimizer.FutureWaste",OptimizerProgression.RedundantMaterialsAt200(c,b,classes,units)));
        s.AppendLine(); s.AppendLine(Loc.T("Optimizer.Milestones"));
        string Level(int? n)=>n.HasValue?Loc.F("Optimizer.AtLevel",n.Value):Loc.T("Optimizer.NotAtCap");
        foreach(var m in e.Milestones) s.AppendLine(Loc.F("Optimizer.MilestoneRow",m.Stat,Level(m.WithUnits),Level(m.WithoutUnits)));
        s.AppendLine(Loc.T("Optimizer.MilestoneHint")); s.AppendLine(Loc.T("Character.MaxHpTpInfo")); s.AppendLine(Loc.T("Optimizer.Pending"));
        return s.ToString();
    }
}
