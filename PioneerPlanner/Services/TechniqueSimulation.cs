using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

internal static class TechniqueSimulation
{
    internal static int ClassPercent(int id,string? cls) => (cls,id) switch
    {
        ("FOnewearl",0 or 3 or 6) or ("FOmar",1 or 4 or 7 or 9) or
        ("FOnewm",1 or 2 or 4 or 5 or 7 or 8) => 30,
        ("FOmarl",9) => 50,
        _ => 0
    };
    internal static decimal Factor(int bonus,int resistance) =>
        (100m+bonus)*Math.Max(0,100-resistance)/10000m;
    internal static int Damage(int mst,int power,int bonus,int resistance) =>
        (int)decimal.Floor((mst+power)*Factor(bonus,resistance)/5m);
    internal static int Heal(int level,int mst) => 50+5*(level-1)+mst/2;
    internal static int Seconds(int level) => 30+10*level;
    internal static int Megid(int baseChance,int edk) => Math.Clamp(baseChance-edk,0,100);
    internal static int? DefaultPower(int id,int level) => id==0 && level==30 ? 1800 : null;

    // Blue Burst reference coefficients restored from v1.0.0; explicit estimates only.
    private static readonly (int Base,int Growth,int LateBase,int LateGrowth)[] Burst =
    [
        (110,50,-85,65),(260,26,30,42),(350,22,370,21),
        (50,50,-125,63),(230,24,0,40),(400,19,470,15),
        (80,50,5,55),(200,22,-30,38),(450,16,565,8),(1180,75,1400,60)
    ];
    internal static int? BurstPower(int id,int level)
    {
        if(id<0 || id>=Burst.Length || level is <1 or >30) return null;
        var b=Burst[id];
        return level<=15 ? b.Base+b.Growth*(level-1) : b.LateBase+b.LateGrowth*(level-1);
    }

    internal sealed record Profile(Guid Id,string Name,string ClassName,int? Mst);
    internal static Profile[] Profiles(IReadOnlyList<Character> roster,string folder)
    {
        if(roster.Count==0) return [];
        using var source=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,"characters.json")));
        using var items=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,"items_catalog.json")));
        var units=OptimizerUnits.Load(items.RootElement.GetProperty("items"),"en");
        var classes=source.RootElement.GetProperty("classes").EnumerateArray().ToArray();
        int? Read(Character c)
        {
            var cls=classes.FirstOrDefault(x=>x.GetProperty("class").GetString()==c.ClassName);
            if(cls.ValueKind!=JsonValueKind.Object) return null;
            var level=cls.GetProperty("levels").EnumerateArray().FirstOrDefault(x=>x.GetProperty("level").GetInt32()==c.Level);
            if(level.ValueKind!=JsonValueKind.Object) return null;
            int cap=cls.GetProperty("maxStatsDisplay").GetProperty("MST").GetInt32();
            int natural=level.GetProperty("statsDisplay").GetProperty("MST").GetInt32();
            int mst=Math.Min(cap,natural+2*c.MindMaterials)+2*c.MagMind;
            foreach(var id in c.UnitIds??[])
            {
                if(string.IsNullOrEmpty(id)) continue;
                if(!units.TryGetValue(id,out var unit)) return null;
                if(unit.Stat is 1 or 8) mst+=unit.Amount;
            }
            return Math.Min(mst,cap);
        }
        return roster.Select(c=>new Profile(c.Id,$"{c.Name} · {c.ClassName} · {c.Level}",c.ClassName,Read(c))).ToArray();
    }
}
