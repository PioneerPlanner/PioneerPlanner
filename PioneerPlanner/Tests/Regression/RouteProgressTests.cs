using System.IO;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static RouteProgress TrackRecipe(MagRecipe recipe,JsonElement catalog,JsonElement tables,bool bank=false)
    {
        var result=MagRecipeValidator.Replay(recipe,catalog,tables);
        var owner=result.Steps[0].Feeder!;
        var plan=bank ? MagBankReplay.Select(result,owner,catalog,tables,true,false,owner,null,0,default) :
            new MagBankReplay.Plan(result,owner,null);
        return new RouteProgress(plan,new(bank,false,false,false,false,owner,plan.Replaced,plan.ExtraFeeds,plan.Comparison?.FirstDifference??0));
    }

    private static void RouteProgressTests(MagRecipe[] recipes,MagRecipe reference,JsonElement catalog,JsonElement tables)
    {
        Run("MAG tracking: Sato partial rows, per-item state, costs, evolutions and ideal waits",()=>
        {
            var route=TrackRecipe(reference,catalog,tables);
            Check(route.Total==551 && route.Runs.Length==8 && route.StateAt(0).Level==5,"Sato start");
            Check(route.IndexAt(7)==0 && route.IndexAt(8)==1 && route.IndexAt(13)==2 &&
                route.Runs[2].Count==215 && route.IndexAt(227)==2 && route.IndexAt(228)==3,"Boundary shifted");
            int done=13+100;
            Check(route.Runs[route.IndexAt(done)].End-done==115 && route.Remaining(done).Sum(p=>p.Count)==438,"Partial amount");
            Check(route.Remaining(done).Single(p=>p.Food==6).Count==227 &&
                route.Remaining(done).Sum(p=>p.Count*GameConstants.FoodPrices[p.Food])==83700-113*60,"Shopping or price");
            Check(route.NextEvolution(0)==13 && route.NextEvolution(12)==13 && route.NextEvolution(13)>13 &&
                route.NextEvolution(551)==null && route.StateAt(551).Form==63 && route.IndexAt(551)==8,"Evolution");
            Check(route.WaitAt(0)==TimeSpan.FromSeconds(183*210) && route.WaitAt(547)==TimeSpan.FromSeconds(210) &&
                route.WaitAt(548)==TimeSpan.Zero && route.WaitAt(551)==TimeSpan.Zero && !route.Remaining(551).Any(),"Wait");
            Throws<ArgumentOutOfRangeException>(()=>route.IndexAt(-1));
            Throws<ArgumentOutOfRangeException>(()=>route.IndexAt(552));
        });
        Run("MAG tracking: every preset preserves item boundaries and required transfers",()=>
        {
            long checkedItems=0;
            foreach (var recipe in recipes)
            {
                var route=TrackRecipe(recipe,catalog,tables);
                var steps=route.Plan.Route.Steps;
                int cursor=0;
                foreach (var run in route.Runs)
                {
                    Check(run.Start==cursor && run.End>cursor && run.End<=steps.Length,"Broken run "+recipe.Id);
                    for (;cursor<run.End;cursor++)
                    {
                        var step=steps[cursor];
                        Check(step.Food==run.Food && (run.AnyOwner || step.Feeder==run.Feeder),"Skipped change "+recipe.Id);
                        if (!run.AnyOwner && MagRouteAnalysis.IsPermanentRare(step.State.Form))
                            Check(cursor==run.End-1,"Rare milestone merged");
                    }
                }
                Check(cursor==steps.Length && route.Runs.Count(r=>r.Transfer)==
                    MagRouteAnalysis.Summarize(route.Plan.Route,route.Plan.Owner).Transfers,"Transfer split");
                checkedItems+=cursor;
            }
            Console.WriteLine($"  Tracked {recipes.Length} presets, {checkedItems} feeds");
        });
        Run("MAG tracking: restored routes replay the same gauges and banking instructions",()=>
        {
            var candidates=recipes.Where(r=>r.Steps.Select(i=>(i.ClassIndex,i.Section)).Distinct().Count()>1).Take(12);
            int checkedRoutes=0;
            foreach (var recipe in candidates)
            foreach (bool bank in new[]{true,false})
            {
                var original=TrackRecipe(recipe,catalog,tables,bank);
                var restored=RouteProgress.Replay(original.Saved,catalog,tables);
                Check(restored.SameRoute(original) && restored.Runs.SequenceEqual(original.Runs),"Replay drift "+recipe.Id);
                if (bank) Check(restored.Runs.Count(r=>r.Transfer)==original.Plan.Comparison!.Transfers,"Bank transfer lost");
                checkedRoutes++;
            }
            Check(checkedRoutes==24,"Missing transfer fixtures");
        });
        Run("MAG tracking: resume, explicit replacement, concurrent updates and corrupt files",()=>
        {
            InTemporaryRoster(root=>{
                var route=TrackRecipe(reference,catalog,tables);
                var alt=TrackRecipe(recipes.Single(x=>x.Id=="deva-physical-100-u6"),catalog,tables);
                var store=new RouteProgressStore(root);
                store.Load(catalog,tables);
                Check(store.Current==null && !File.Exists(store.FilePath),"Opened slot wrote data");
                store.Save(route,113);
                var second=new RouteProgressStore(root);
                second.Load(catalog,tables);
                Check(second.Current?.Done==113 && second.Current.Route.SameRoute(route),"Resume");
                Throws<InvalidOperationException>(()=>second.Save(alt,1));
                Throws<InvalidDataException>(()=>second.Save(route,route.Total+1));
                store.Save(route,551);
                Throws<InvalidOperationException>(()=>second.Save(alt,1,true));
                second.Load(catalog,tables);
                Check(second.Current?.Done==551,"Completed progress lost");
                second.Save(alt,1,true);
                store.Load(catalog,tables);
                Check(store.Current?.Done==1 && store.Current.Route.SameRoute(alt),"Wrong replacement");
                store.Save(alt,0);
                var broken=File.ReadAllText(store.FilePath).Replace("\"Done\":0","\"Done\":1");
                File.WriteAllText(store.FilePath,broken);
                Throws<InvalidDataException>(()=>store.Load(catalog,tables));
                Throws<InvalidDataException>(()=>store.Save(route,2,true));
                Check(File.ReadAllText(store.FilePath)==broken && !File.Exists(Path.Combine(root,"Saves","characters.json")),"Unrelated or corrupt data overwritten");
            });
        });
        Run("MAG tracking: malformed recipes, changed data and bilingual controls",()=>
        {
            var recipe=TrackRecipe(reference,catalog,tables).Saved;
            foreach (var bad in new[]{ recipe with { ReplayId="stale" },recipe with { Items=[] },
                recipe with { Items=[new(12,recipe.Owner,1)] },recipe with { Items=[new(0,new(-1,5),10)] },
                recipe with { Items=[new(1,recipe.Owner,10000),new(2,recipe.Owner,1)] } })
                Throws<InvalidDataException>(()=>RouteProgress.Replay(bad,catalog,tables));
            foreach(string k in new[]{"Finish","Quantity","Resume","Next","Auto","Bank","Invalid","Total","Saved","Wait","Undo","Replace"})
            foreach (bool fr in new[]{true,false})
            {
                var key="Track."+k;
                Check(Loc.T(key,fr)!=key && !string.IsNullOrEmpty(string.Format(Loc.T(key,fr),1,2,3,4)),key);
            }
        });
    }
}
