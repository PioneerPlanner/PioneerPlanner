using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using PioneerPlanner.Localization;
using static PioneerPlanner.Services.GameConstants;
using static PioneerPlanner.Services.MagPlanner;

namespace PioneerPlanner.Services;

// All counters are numbers of items already fed, never levels or UI row numbers.
internal sealed record RouteContext(bool Bank, bool Free, bool Manual, bool Shorter,
    bool PreferPrimary, Character Primary, bool Replaced, int Extra, int Divergence);

internal sealed class RouteProgress
{
    internal sealed record Run(int Start, int End, int Food, Character Feeder, bool Transfer, bool AnyOwner)
    {
        internal int Count => End - Start;
    }
    internal sealed record Instruction(int Food, Character Feeder, int Count);
    internal sealed record Recipe(Character Owner, int Examined, RouteContext Context, Instruction[] Items, string ReplayId);
    internal MagBankReplay.Plan Plan { get; }
    internal RouteContext Context { get; }
    internal Recipe Saved { get; }
    internal Run[] Runs { get; }
    internal int Total => Plan.Route.Steps.Length;
    internal bool SameRoute(RouteProgress other) => Context.Bank == other.Context.Bank && Saved.ReplayId == other.Saved.ReplayId;

    internal RouteProgress(MagBankReplay.Plan plan, RouteContext context)
    {
        Plan=plan;
        Context=context;
        var steps=plan.Route.Steps;
        if (!plan.Route.Found || steps.Length is <1 or >10000) throw Invalid();
        var items=new List<Instruction>();
        var runs=new List<Run>();
        using var buffer=new MemoryStream();
        using var writer=new BinaryWriter(buffer);
        for (int i=0;i<steps.Length;i++)
        {
            var step=steps[i];
            var who=step.Feeder ?? plan.Owner;
            var state=step.State;
            // Keep every real feeder for replay, including optional changes after a rare evolution.
            if (items.Count>0 && items[^1].Food==step.Food && items[^1].Feeder==who)
                items[^1]=items[^1] with {Count=items[^1].Count+1};
            else items.Add(new(step.Food,who,1));

            bool RareBefore(int index) => index>0 && MagRouteAnalysis.IsPermanentRare(steps[index-1].State.Form);
            bool any=!context.Bank && RareBefore(i);
            bool transfer=i>0 && !any && who!=(steps[i-1].Feeder ?? plan.Owner);
            if (i==0 || transfer || step.Food!=steps[i-1].Food || (RareBefore(i) && !RareBefore(i-1)))
                runs.Add(new(i,i+1,step.Food,who,transfer,any));
            else runs[^1]=runs[^1] with {End=i+1};

            writer.Write(step.Food); writer.Write(who.ClassIndex); writer.Write(who.Section);
            writer.Write(state.Form); writer.Write(state.IQ); writer.Write(state.Synchro);
            foreach (int value in state.Stats) writer.Write(value);
            writer.Write(state.PB.Length);
            foreach (int pb in state.PB) writer.Write(pb);
        }
        Runs=runs.ToArray();
        Saved=new(plan.Owner,plan.Route.Examined,context,items.ToArray(),Convert.ToHexString(SHA256.HashData(buffer.ToArray())));
    }

    internal int IndexAt(int done)
    {
        if (done<0 || done>Total) throw new ArgumentOutOfRangeException(nameof(done));
        return done==Total ? Runs.Length : Array.FindIndex(Runs,r => r.End>done);
    }

    internal MagSimulator StateAt(int done) => done==0 ? new() { Stats=InitialMagStats(),Synchro=InitialMagSynchro }
        : Plan.Route.Steps[done-1].State;

    internal int? NextEvolution(int done)
    {
        int form=StateAt(done).Form;
        for (int i=done;i<Total;i++) if (Plan.Route.Steps[i].State.Form!=form) return i+1;
        return null;
    }

    internal (int Food,int Count)[] Remaining(int done) =>
        Plan.Route.Steps.Skip(done).GroupBy(s=>s.Food).Select(g=>(g.Key,g.Count())).ToArray();

    // Idealized wait only. First set available now, three items every 210 seconds.
    internal TimeSpan WaitAt(int done) => TimeSpan.FromSeconds(Math.Max(0,Total-done-1)/3*210);

    internal static InvalidDataException Invalid() => new(Loc.T("Track.Invalid"));
    internal static RouteProgress Replay(Recipe saved, JsonElement catalog, JsonElement tables)
    {
        static bool Valid(Character? c) => c!=null && (uint)c.ClassIndex<Classes.Length && (uint)c.Section<Sections.Length;
        if (saved==null || !Valid(saved.Owner) || saved.Context is not {} context || !Valid(context.Primary) ||
            saved.Examined<0 || saved.Items is not {Length: >0 and <=10000} ||
            saved.Items.Any(i=>i==null || !Valid(i.Feeder) || (uint)i.Food>=FoodIds.Length || i.Count is <1 or >10000) ||
            saved.Items.Sum(i=>i.Count)>10000 || context.Extra<0 || context.Divergence<0) throw Invalid();

        int Param(int id,string key) => catalog.GetProperty($"02{id:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
        var steps=new List<Step>();
        var state=new MagSimulator { Stats=InitialMagStats(), Synchro=InitialMagSynchro };
        var previous=saved.Items[0].Feeder;
        foreach (var item in saved.Items)
        {
            var who=item.Feeder;
            if (context.Bank && previous!=who) state.Bank();
            previous=who;
            for (int i=0;i<item.Count;i++)
            {
                state.Feed(tables[Param(state.Form,"FeedTable")][item.Food],who.ClassIndex/4,
                    who.Section,who.ClassIndex%2==1,f=>Param(f,"PhotonBlast"));
                steps.Add(new(item.Food,state.Copy(),who));
            }
        }
        var result=new Result(true,steps.ToArray(),saved.Examined);
        var comparison=!context.Bank && saved.Items.Any(i=>i.Feeder!=previous)
            ? MagBankReplay.Compare(result,saved.Owner,catalog,tables) : null;
        var route=new RouteProgress(new(result,saved.Owner,comparison,context.Replaced,context.Extra),context);
        if (route.Saved.ReplayId!=saved.ReplayId) throw Invalid();
        return route;
    }
}

// One user-controlled resume slot. Opening or calculating another plan never changes it.
// A null root is an isolated in-memory session, used by shells without a profile.
internal sealed class RouteProgressStore(string? root)
{
    internal sealed record Position(RouteProgress Route, int Done);
    private sealed record Payload(int Version, RouteProgress.Recipe Route, int Done);
    private sealed record Envelope(Payload Data,string Digest);
    private string? revision;
    private bool ready;
    private string Folder => Path.Combine(root!,"Saves");
    internal string FilePath => Path.Combine(Folder,"mag-route-v1.json");
    internal Position? Current { get; private set; }
    private static string Digest(Payload value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    private string? Read()
    {
        try { return StrictSaveText.Read(FilePath,2*1024*1024,Loc.T("Track.Invalid")); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    internal void Load(JsonElement catalog, JsonElement tables)
    {
        ready=false;
        Current=null;
        if (root!=null)
        {
            revision=Read();
            if (revision!=null)
            {
                var file=JsonSerializer.Deserialize<Envelope>(revision);
                if (file?.Data is not {Version:1} value || file.Digest!=Digest(value)) throw RouteProgress.Invalid();
                var route=RouteProgress.Replay(value.Route,catalog,tables);
                if (value.Done<0 || value.Done>route.Total) throw RouteProgress.Invalid();
                Current=new(route,value.Done);
            }
        }
        ready=true;
    }

    internal void Save(RouteProgress route,int done,bool replace=false)
    {
        if (!ready || done<0 || done>route.Total) throw RouteProgress.Invalid();
        if (!replace && Current!=null && !route.SameRoute(Current.Route)) throw new InvalidOperationException(Loc.T("Track.Replace"));
        if (root!=null)
        {
            var data=new Payload(1,route.Saved,done);
            string json=JsonSerializer.Serialize(new Envelope(data,Digest(data)));
            using var guard=ProfileWriteLock.Acquire(Folder,"mag-route.write.lock");
            ProfileWriteLock.RequireRevision(revision,Read());
            ProfileWriteLock.AtomicWrite(FilePath,json);
            revision=json;
        }
        Current=new(route,done);
    }
}
