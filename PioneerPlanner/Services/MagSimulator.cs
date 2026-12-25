using static PioneerPlanner.Services.GameConstants;
using System;
using System.Linq;
using System.Text.Json;
namespace PioneerPlanner.Services;

public sealed class MagSimulator
{
    public int Form, IQ, Synchro;
    public int[] Stats = new int[4]; // DEF POW DEX MIND, hundredths
    public int[] PB = Array.Empty<int>();
    public int Level => Stats[0]/StatScale + Stats[1]/StatScale + Stats[2]/StatScale + Stats[3]/StatScale;
    private static readonly int[] StatOrder = { 0, 1, 3, 2 };

    // Explicit storage operation, independent of feeding and evolution.
    public void Bank()
    {
        for (int i = 0; i < Stats.Length; i++) Stats[i] &= ~1;
    }
    public MagSimulator Copy() => new()
    {
        Form = Form, IQ = IQ, Synchro = Synchro, Stats = (int[])Stats.Clone(), PB = (int[])PB.Clone()
    };
    public void Feed(JsonElement food, int category, int section, bool female, Func<int, int> photon)
    {
        string[] keys = GameConstants.StatKeys;
        foreach (int i in StatOrder)
        {
            int d = food.GetProperty(keys[i]).GetInt32(), p = Stats[i]%StatScale;
            if (d == 0 || (d<0 && -d >= p))
                continue;
            if (Level<MaxMagLevel) Stats[i] += d;
            else if (Level == MaxMagLevel) Stats[i] += Math.Min(d, StatScale-1-p);
        }
        IQ = Math.Clamp(IQ+food.GetProperty("IQ").GetInt32(), 0, MaxMagIQ);
        Synchro = Math.Clamp(Synchro+food.GetProperty("Synchro").GetInt32(), 0, MaxMagSynchro);
        int next = Evolution(category, section, female);
        if (next != Form)
        {
            Form = next;
            int pb = photon(next);
            if (pb >= 0 && pb<GameConstants.PhotonBlastNames.Length && PB.Length<MaxPhotonBlasts && !PB.Contains(pb)) PB = PB.Append(pb).ToArray();
        }
    }

    int Evolution(int c, int id, bool female)
    {
        if (MagCells.IsCellForm(Form)) return Form;
        int l = Level, p = Stats[1]/StatScale, d = Stats[2]/StatScale, m = Stats[3]/StatScale, f = Stats[0]/StatScale;
        int stage = Form == 0?0:Form is 1 or 13 or 25?1:Form is 2 or 3 or 4 or 11 or 14 or 15 or 20 or 26 or 27?2:Form<39?3:4;
        if (l >= FirstEvolutionLevel && l<SecondEvolutionLevel && stage<1)
            return new[] { 1, 13, 25 }[c];
        int mask = p>d && p>m?8:d>p && d>m?16:m>p && m>d?32:256;
        if (l >= SecondEvolutionLevel && l<ThirdEvolutionLevel && stage<2)
        {
            return Form switch
            {
                13 => (mask & 0x110) != 0 ? 2 : mask == 8 ? 3 : mask == 32 ? 11 : Form,
                1 => (mask & 0x108) != 0 ? 14 : mask == 16 ? 15 : mask == 32 ? 4 : Form,
                25 => (mask & 0x120) != 0 ? 26 : mask == 8 ? 27 : mask == 16 ? 20 : Form,
                _ => Form
            };
        }
        if (l<ThirdEvolutionLevel || l%EvolutionInterval != 0 || stage >= 4)
            return Form;
        int g = id%3;
        if (l >= RareEvolutionLevel && (g == 0?p+m == f+d:g == 1?p+d == m+f:p+f == m+d))
        {
            return MagEvolutionRules.Rare(c, id, female);
        }
        bool even = id%2 == 0;
        if (c == 2)
        {
            if ((mask&0x120) != 0)
                return f >= 45?36:even?(p<d?30:28):(p<d?23:9);
            if (mask == 8)
                return f >= 45?35:even?(d<m?31:37):(d<m?28:32);
            if (mask == 16)
                return f >= 45?36:even?(m<p?21:17):(m<p?18:12);
        }
        if (c == 1)
        {
            if ((mask&0x110) != 0)
                return even?(m<p?12:6):(m<p?10:5);
            if (mask == 8)
                return even?(d<m?12:6):(d<m?10:38);
            if (mask == 32)
                return even?(p<d?8:5):(p<d?24:30);
        }
        if (c == 0)
        {
            if ((mask&0x108) != 0)
                return even?(d<m?12:5):(d<m?8:6);
            if (mask == 16)
                return even?(m<p?23:19):(m<p?18:16);
            if (mask == 32)
                return even?(p<d?7:30):(p<d?22:36);
        }
        return Form;
    }
}
