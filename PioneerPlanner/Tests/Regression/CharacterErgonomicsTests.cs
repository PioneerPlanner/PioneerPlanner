using System.IO;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static (Character Character,ComparedBuild Goal) OutdatedGoal()
    {
        var c = new Character { Name="Test",ClassName="RAmar",SectionId="Yellowboze",Level=132 };
        var slots = OptimizerMaterials.DefaultSlots(OptimizerMode.Standard);
        var constraints = new OptimizerConstraints(new(OptimizerSetup.FromCharacter(c),200),OptimizerMode.Standard,new(),false,slots);
        var build = new OptimizerBuild(new(57,48,60,18,25,125,125),new(20,150,30,0),slots,[],0,6,1);
        var goal = new ComparedBuild(constraints,build,["ATP","DFP"],new(250,208,42,0,0),[]);
        Check(CharacterBuildPlan.TryAttach(c,goal),"Could not attach test goal");
        MaterialInference.Apply(c,[87,48,56,34,25,125,0]);
        return (c,goal);
    }

    private static void CharacterErgonomicsTests(string data)
    {
        Run("Character: saved budget takes precedence over obsolete material instructions", () =>
        {
            var (c,_) = OutdatedGoal();
            using var classes = JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"characters.json")));
            using var items = JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"items_catalog.json")));
            var goal = OptimizerBuildFiles.Deserialize(c.TargetBuild!,classes.RootElement.GetProperty("classes"),
                OptimizerUnits.Load(items.RootElement.GetProperty("items"),"fr"),data);
            var state = CharacterBuildPlan.Review(c,goal);
            Check(state.HasExcess && !state.PastLevel && !state.MagChanged && state.NeedsReview,"Wrong reason");
            Check(state.CurrentBudget == new MaterialBudget(250,250,0,0,125) && goal.Budget.CommonRemaining==42,"Mixed budgets");
            Check(state.Target.SequenceEqual(new[]{57,60,48,18,25,125,125}) &&
                Enumerable.Range(0,7).All(i => state.ToUse(i)==null),"Obsolete recommendation");
            MaterialInference.Apply(c,[57,48,48,18,25,125,0]);
            var live = CharacterBuildPlan.Review(c,goal);
            Check(!live.NeedsReview && live.ToUse(1)==12 && live.ToUse(6)==125 && live.ToUse(2)==0,"Valid progress hidden");
        });
        Run("Character: new setup uses current profile and original constraints without saving", () =>
        {
            var (c,goal) = OutdatedGoal();
            var original = JsonSerializer.Serialize(c);
            var prior = goal.Constraints;
            var locked = goal with { Constraints=prior with { KeepMag=true, Request=prior.Request with { TargetLevel=100 } } };
            var review = CharacterBuildPlan.Review(c,locked);
            Check(review.MagChanged && review.PastLevel,"Missing simultaneous conflicts");
            var next = CharacterBuildPlan.Prepare(OptimizerSetup.FromCharacter(c),locked);
            Check(next.Request.TargetLevel==200 && !next.KeepMag && next.Additional==new MaterialAllocation() &&
                next.Request.Profile.PowerMaterials==87 && next.Request.Profile.DefenseMaterials==56,"Reused an obsolete constraint");
            var rare = goal with { Constraints=prior with { RequiredMagForm=GameConstants.FirstRareForm, Request=prior.Request with { TargetLevel=170 },
                Mode=OptimizerMode.Custom, UnitSlots=[null,"",OptimizerMaterials.GodBattle,""] } };
            next=CharacterBuildPlan.Prepare(OptimizerSetup.FromCharacter(c),rare);
            Check(next.Mode==OptimizerMode.Custom && next.Request.TargetLevel==170 && next.RequiredMagForm==GameConstants.FirstRareForm &&
                next.UnitSlots.SequenceEqual(rare.Constraints.UnitSlots) && original==JsonSerializer.Serialize(c),"Setup lost configuration or wrote to character");
            Check(CharacterBuildPlan.Prepare(OptimizerSetup.FromCharacter(c),null).Mode==OptimizerMode.Standard,"Wrong first setup");
        });
        Run("Materials: stepper boundaries, malformed drafts and independent pools for all classes", () =>
        {
            foreach (var name in GameConstants.Classes)
            {
                bool android=MaterialInference.IsAndroid(name);
                int max=MaterialInference.CommonLimit(name);
                string[] inputs=[(max-1).ToString(),"0","1","0","0","124","0"];
                var full = new MaterialDraft(name,inputs);
                Check(full.IsValid && full.CommonUsed==max && !full.CanAdd(0) && full.CanSubtract(0) && !full.CanSubtract(3) &&
                    full.CanAdd(5) && full.CanAdd(6)==!android, "Failed boundary "+name);
                inputs[2]="2";
                var over = new MaterialDraft(name,inputs);
                Check(!over.IsValid && over.CommonUsed==max+1 && over.CanSubtract(2) && !over.CanAdd(3),"Overspend");
                foreach (string invalid in new[]{"","-1","9999999999999999999999999","0x32"})
                {
                    inputs[0]=invalid;
                    var broken = new MaterialDraft(name,inputs);
                    Check(!broken.IsValid && broken.CommonUsed==null && !broken.CanAdd(2) && broken.CanAdd(5),"Invalid input treated as zero");
                }
                inputs[0]="0"; inputs[1]="1"; inputs[6]="1"; inputs[5]="125";
                var test = new MaterialDraft(name,inputs);
                Check(test.IsValid==!android && !test.CanAdd(5),"Android or HP limit");
            }
        });
        Run("Materials: unequipped preview agrees with optimizer for 12 classes and 3 levels", () =>
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"characters.json")));
            var classes=doc.RootElement.GetProperty("classes");
            foreach (var name in GameConstants.Classes)
            foreach (int level in new[]{1,132,200})
            {
                var cls=classes.EnumerateArray().Single(x => x.GetProperty("class").GetString()==name);
                var natural=cls.GetProperty("levels").EnumerateArray().Single(x => x.GetProperty("level").GetInt32()==level).GetProperty("statsDisplay");
                var caps=cls.GetProperty("maxStatsDisplay");
                bool android=MaterialInference.IsAndroid(name);
                var c=new Character{ ClassName=name,Level=level,MagDef=5,MagPow=100 };
                int[] counts=[17,android?0:42,5,6,68,125,android?0:125];
                var preview=MaterialDraft.Preview(c,natural,caps,counts);
                Check(MaterialInference.Read(c).Sum()==0,"Preview saved a draft");
                MaterialInference.Apply(c,counts);
                var expected=OptimizerMaterials.Project(new(new(OptimizerSetup.FromCharacter(c),level),OptimizerMode.Standard,new(),false,[]),classes);
                for (int i=0;i<7;i++)
                {
                    var r=expected.Single(x=>x.Stat==MaterialInference.Keys[i]);
                    Check(preview[i]==(r.Effective,r.Excess),"Preview mismatch "+name+" "+level+" "+r.Stat);
                }
            }
        });
    }
}
