using System.Text.Json;
using PioneerPlanner.Services;
using PioneerPlanner.Models;
using static PioneerPlanner.Services.GameConstants;

var data = Path.Combine(AppContext.BaseDirectory, "Data");
using var itemDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"items_catalog.json")));
using var tableDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(data,"items.json")));
var catalog = itemDoc.RootElement.GetProperty("items");
var tables = tableDoc.RootElement.GetProperty("MagFeedResults");
var recipes = MagRecipeService.Load().Recipes;
int count=0;
void Check(bool ok,string label)
{
    if (!ok) throw new Exception(label);
    count++;
}
int Param(int f,string key) => catalog.GetProperty($"02{f:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
void Feed(MagSimulator state,int food,MagPlanner.Character c) =>
    state.Feed(tables[Param(state.Form,"FeedTable")][food],c.ClassIndex/4,c.Section,c.ClassIndex%2==1,f=>Param(f,"PhotonBlast"));
var human = new MagPlanner.Character(0,0);
var mag = new MagSimulator { Stats=InitialMagStats() };
foreach(int f in new[]{0,0,0,6,6,6,6,6,6,6}) Feed(mag,f,human);
var bank = mag.Copy();
bank.Bank();
var once = bank.Copy();
bank.Bank();
Check(once.Stats.SequenceEqual(bank.Stats) && bank.IQ==mag.IQ && bank.Synchro==mag.Synchro,"Bank should be idempotent");
Feed(mag,0,human); Feed(bank,0,human);
Check(mag.Level==10 && mag.Form==1 && mag.Stats[2]==300 && mag.PB.SequenceEqual(new[]{0}),"Control");
Check(bank.Level==9 && bank.Form==0 && bank.Stats[2]==299 && bank.PB.Length==0,"Bank");
for(int budget=0;budget<=3;budget++)
{
    var route=MagPlanner.Search(catalog,tables,-1,[5,1,0,0],0,0,false,default,allowed:[2],budget:budget);
    Check(route.Examined==Math.Min(budget,2) && route.Found==(budget>=2),"Budget "+budget);
}
var kama=new MagSimulator { Form=6, Stats=[500,4994,4492,0] };
var solo=kama.Copy();
var helper=MagLateTransfer.Feed(kama,10,63,human,true,catalog,tables);
Check(kama.Form==63 && kama.Level==100 && helper==new MagPlanner.Character(9,0),"98 to 100");
Check(MagLateTransfer.Feed(solo,10,63,human,false,catalog,tables)==human && solo.Form==57,"No transfer");
var bhima = new MagRecipe("same-level",64,[20,9,41,30],[0,3,2],
    [new(10,100,0,0),new(3,200,0,0),new(6,243,0,0),new(0,1,9,1)]);
var same=MagRecipeValidator.Replay(bhima,catalog,tables);
Check(same.Found && same.Steps.Length==544 && same.Steps[^2].State.Level==100 && same.Steps[^1].State.Form==64,"Bhima");
Check(!MagRecipeSelection.ReplayExact(bhima with { Steps=[new(10,10001,0,0)] },catalog,tables).Found,"Quantity limit");
var skyly=new MagPlanner.Character(0,2);
var rati=MagLateTransfer.Find(catalog,tables,58,[15,35,13,37],[],skyly,false,null,0,default).Item1;
Check(rati.Found && rati.Steps.Length<=416 && rati.Steps.All(s=>s.Feeder==skyly) && rati.Steps[^1].State.Form==58 &&
    rati.Steps[^1].State.Stats.Select(x=>x/100).SequenceEqual(new[]{15,35,13,37}),"Rati outside catalogue");
Console.WriteLine($"Rati 15/35/13/37: {rati.Steps.Length} feeds");
var withPB=MagLateTransfer.Find(catalog,tables,58,[15,35,13,37],[0,2,3],skyly,false,[1,9],0,default).Item1;
Check(withPB.Found && withPB.Steps.All(s=>s.Food is 1 or 9) && withPB.Steps[^1].State.PB.Order().SequenceEqual(new[]{0,2,3}),"Food and PB filter");
Check(!MagLateTransfer.Find(catalog,tables,58,[15,35,13,37],[],skyly,false,[],0,default).Item1.Found,"Empty supplies");
try { MagBankReplay.Compare(same,human,catalog,tables,new CancellationToken(true)); throw new Exception("Cancellation"); }
catch(OperationCanceledException) { count++; }
var fast=MagRecipeSelection.FindFree(catalog,tables,[5,1,0,0],[],skyly,null,2,default).Item1;
Check(fast.Found && fast.Steps.Length==2 && fast.Steps.All(s=>s.Food==2),"Short route");
var reference=recipes.Single(r=>r.Id=="sato-physical-estlla-pilla-mylla-100-u100");
var standard=MagRecipeValidator.Replay(reference,catalog,tables);
var startOwner=standard.Steps[0].Feeder!;
var unrounded=MagBankReplay.Select(standard,startOwner,catalog,tables,false,false,startOwner,null,0,default);
Check(unrounded.Route==standard && unrounded.Comparison is { SameGoal:false } &&
    unrounded.Comparison.Rounded.Steps[^1].State.Level==99,"Default route changed");
var blocked=MagBankReplay.Select(standard,startOwner,catalog,tables,true,false,startOwner,[],0,default);
Check(!blocked.Route.Found && blocked.Route.Steps.Length==0,"Invalid bank route exposed");
var ownerRA=new MagPlanner.Character(4,0);
var diwari=recipes.Single(r=>r.Id=="diwari-physical-200-solo-u83");
var primary=MagLateTransfer.Replay(diwari,catalog,tables,ownerRA,true,[],default);
Check(primary.Found && MagLateTransfer.UsesPrimary(primary,ownerRA,diwari.TargetForm),"Primary owner");
var preferred=MagBankReplay.Select(primary,ownerRA,catalog,tables,true,true,ownerRA,null,0,default);
Check(preferred.Route.Found ? MagLateTransfer.UsesPrimary(preferred.Route,ownerRA,diwari.TargetForm) :
    preferred.Route.Steps.Length==0,"Invalid primary fallback");
int found=0, rejected=0;
var goals=new int[][] { [5,1,0,0],[5,5,0,0],[5,0,5,0],[5,0,0,5],[8,4,5,3] };
for (int c=0;c<12;c++)
for (int id=0;id<10;id++)
foreach (int index in new[]{0,1+(c+id)%4})
{
    var owner=new MagPlanner.Character(c,id);
    var result=MagFreePlanner.Find(catalog,tables,goals[index],[],owner,null,0,default).Item1;
    Check(MagRouteAnalysis.Matches(result,owner,owner,-1,true,true,false,goals[index],[]),"Free route");
    found++;
}
var rareCases=new (int target,int cls,int section,int[] goal)[] {
    (57,0,0,[5,50,45,0]), (58,0,1,[5,45,45,5]), (59,1,0,[5,50,45,0]),
    (60,5,0,[5,50,45,0]), (61,4,0,[5,50,45,0]), (62,5,2,[5,45,50,0]),
    (63,9,0,[5,50,45,0]), (64,9,1,[5,45,45,5]), (65,8,0,[5,50,45,0]) };
foreach (var (target,cls,id,goal) in rareCases)
{
    foreach (int mode in new[]{0,1,2})
    {
        var result=MagPlanner.Search(catalog,tables,target,goal,cls/4,id,cls%2==1,default,
            width:65,limit:1600,mode:mode,budget:70000);
        if(id==1)
        {
            Check(!result.Found && result.Examined==0,"Invalid Greennill balance");
            rejected++;
        }
        else
        {
            Check(result.Found && result.Steps[^1].State.Form==target && result.Examined<=70000,"Rare "+target);
            found++;
        }
    }
    var (advanced,feeder)=MagRecipeSelection.FindAdvanced(catalog,tables,target,goal,[],true,null,0,default);
    Check(MagRouteAnalysis.Matches(advanced,feeder,feeder,target,false,true,false,goal,[]),"Advanced "+target);
    found++;
}
Console.WriteLine($"Generation: {found} routes, {rejected} incompatible fixed-owner requests");
int transfers=0, failed=0, feeds=0, extra=0, replaced=0, unavailable=0;
foreach(var recipe in recipes)
{
    var original=MagRecipeValidator.Replay(recipe,catalog,tables);
    Check(original.Found,recipe.Id);
    feeds+=original.Steps.Length;
    var owner=original.Steps[0].Feeder!;
    var check=MagBankReplay.Compare(original,owner,catalog,tables);
    if(check.Transfers>0) transfers++;
    if(check.SameGoal) continue;
    failed++;
    Check(check.FirstDifference>0,recipe.Id+" first difference");
    var plan=MagBankReplay.Select(original,owner,catalog,tables,true,false,owner,null,0,default);
    if(!plan.Route.Found)
    {
        Check(plan.Route.Steps.Length==0,recipe.Id+" unverified output");
        unavailable++;
        continue;
    }
    if(plan.ExtraFeeds>0) extra++;
    if(plan.Replaced) replaced++;
    var state=new MagSimulator { Stats=InitialMagStats(), Synchro=InitialMagSynchro };
    MagPlanner.Character? prior=null;
    foreach(var step in plan.Route.Steps)
    {
        var c=step.Feeder??plan.Owner;
        if(prior!=null && prior!=c) state.Bank();
        Feed(state,step.Food,c);
        if(!state.Stats.SequenceEqual(step.State.Stats) || !state.PB.SequenceEqual(step.State.PB) ||
            state.Form!=step.State.Form || state.IQ!=step.State.IQ || state.Synchro!=step.State.Synchro)
            throw new Exception(recipe.Id+" trajectory");
        prior=c;
    }
    Check(state.Form==recipe.TargetForm && state.PB.SequenceEqual(recipe.PhotonBlasts) &&
        state.Stats.Select(x=>x/100).SequenceEqual(recipe.FinalStats),recipe.Id+" repair");
}
Console.WriteLine($"Catalog: {recipes.Length}, feeds: {feeds}, transfers: {transfers}, bank mismatches: {failed}");
Console.WriteLine($"Extra feed: {extra}, replacement: {replaced}, unavailable: {unavailable}");
Check(feeds==2133083 && recipes.Length==1962 && transfers==1874 && failed==365,"Catalogue baseline");
Check(extra+replaced==failed && unavailable==0,"Repair accounting");
Console.WriteLine($"PASS: {count} checks");
