using System;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

/// <summary>Infers material counts from actual unequipped character stats; capped values yield a minimum estimate unless compatible saved counts can be retained.</summary>
internal static class MaterialInference
{
    internal static readonly string[] Keys = { "ATP", "MST", "DFP", "EVP", "LCK", "HP", "TP" };
    internal static bool IsAndroid(string cls) => cls is "HUcast" or "HUcaseal" or "RAcast" or "RAcaseal";
    internal static int CommonLimit(string cls) => cls is "HUmar" or "RAmar" or "RAmarl" or "FOmar" or "FOmarl" ? 250 : 150;
    internal static int[] Read(Character c) => new[] { c.PowerMaterials, c.MindMaterials, c.DefenseMaterials, c.EvadeMaterials, c.LuckMaterials, c.HpMaterials, c.TpMaterials };
    internal static void Apply(Character c, int[] v)
    {
        c.PowerMaterials=v[0]; c.MindMaterials=v[1]; c.DefenseMaterials=v[2]; c.EvadeMaterials=v[3]; c.LuckMaterials=v[4]; c.HpMaterials=v[5]; c.TpMaterials=v[6];
    }
    private static long TpBase(string cls, int level, int mst) => (long)((cls.StartsWith("FO", StringComparison.Ordinal) ? 1.5 : 1.0) * (mst + (long)level - 1));
    internal static int[] SuggestedStats(Character c, JsonElement natural, JsonElement caps, int[]? draftCounts = null)
    {
        var counts = draftCounts ?? Read(c); var result = new int[7];
        bool android = IsAndroid(c.ClassName);
        for (int i=0;i<7;i++)
        {
            if (android && (i==1 || i==6)) { result[i]=0; continue; }
            long baseline = i==6 ? TpBase(c.ClassName,c.Level,Math.Min(result[1],caps.GetProperty("MST").GetInt32())) : natural.GetProperty(Keys[i]).GetInt32();
            long value = baseline + 2L * Math.Max(0,counts[i]);
            result[i]=(int)Math.Clamp(value,0L,int.MaxValue);
        }
        return result;
    }
    internal static bool TryInfer(string cls, int level, JsonElement natural, JsonElement caps, int[] actual, out int[] counts, out string error, out int statIndex, int[]? preferredCounts = null)
    {
        counts = new int[7]; error = ""; statIndex = -1;
        if(actual.Length!=7 || level<1 || level>200) { error="L095"; return false; }
        bool android=IsAndroid(cls);
        for(int i=0;i<7;i++)
        {
            statIndex=i;
            if(actual[i]<0) { error="L095"; return false; }
            if(android && (i==1 || i==6))
            {
                if(actual[i]!=0) { error="L097"; return false; }
                continue;
            }
            // Only the displayed cap can conceal a one-point overshoot.
            // A raw value above it still has to be reachable in increments of two.
            bool capped = i<5 && actual[i]==caps.GetProperty(Keys[i]).GetInt32();
            long baseline=i==6 ? TpBase(cls,level,Math.Min(actual[1],caps.GetProperty("MST").GetInt32())) : natural.GetProperty(Keys[i]).GetInt32();
            long diff=actual[i]-baseline;
            if(diff<0 || (!capped && diff%2!=0)) { error="L097"; return false; }
            // A displayed cap may hide an extra point or additional materials.
            long required=(diff+1)/2;
            if(required>(i<5?CommonLimit(cls):125)) { error="L098"; return false; }
            counts[i]=(int)required;
        }
        statIndex=-1;
        int remaining = CommonLimit(cls)-counts.Take(5).Sum();
        if(remaining<0) { error="L098"; return false; }
        // If a capped stat was already recorded, keep that count where feasible.
        if(preferredCounts is { Length: 7 })
        {
            var retained=(int[])counts.Clone();
            for(int i=0;i<5;i++)
            {
                if(android && i==1) continue;
                if(actual[i]==caps.GetProperty(Keys[i]).GetInt32() && preferredCounts[i]>=counts[i] && preferredCounts[i]<=CommonLimit(cls))
                    retained[i]=preferredCounts[i];
            }
            // Keep compatible recorded counts together, never partially invent them.
            if(retained.Take(5).Sum()<=CommonLimit(cls)) counts=retained;
        }
        return true;
    }
}
