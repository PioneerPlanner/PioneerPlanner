using System;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;
using PioneerPlanner.Views;
using static PioneerPlanner.Services.GameConstants;

internal static partial class Program
{
    private static void MagTransferModelTests(JsonElement catalog, JsonElement tables, MagRecipe[] recipes)
    {
        Run("MAG audit: Sato transfer rounding sensitivity is hypothetical and isolated", () =>
        {
            var recipe=recipes.Single(r=>r.Id=="sato-physical-estlla-pilla-mylla-100-u100");
            var verified=MagRecipeValidator.Replay(recipe,catalog,tables);
            Check(verified.Found && verified.Steps.Length==738,"Original witness changed");
            var normal=verified.Steps[^1].State;
            Check(normal.Form==63 && normal.Level==100 && normal.Stats.SequenceEqual(new[]{501,5000,4589,0}),"Unrounded witness changed");
            var alternative=new MagSimulator{Stats=InitialMagStats(),Synchro=InitialMagSynchro};
            MagRecipeStep? previous=null;
            int Param(int form,string key)=>catalog.GetProperty($"02{form:X2}").GetProperty("parameters").GetProperty(key).GetInt32();
            foreach(var step in recipe.Steps)
            {
                // Experimental only; this deliberately does not change Feed or the production planner.
                if(previous!=null && (step.ClassIndex!=previous.ClassIndex || step.Section!=previous.Section))
                    for(int i=0;i<4;i++) alternative.Stats[i] &= ~1;
                for(int i=0;i<step.Quantity;i++)
                    alternative.Feed(tables[Param(alternative.Form,"FeedTable")][step.Food],step.ClassIndex/4,step.Section,step.ClassIndex%2==1,f=>Param(f,"PhotonBlast"));
                previous=step;
            }
            Check(alternative.Form==37 && alternative.Level==99 && alternative.Stats.SequenceEqual(new[]{501,4999,4588,0}),"Alternative witness changed");
            Check(normal.PB.SequenceEqual(alternative.PB),"Witness PB changed");
            var repeat=MagRecipeValidator.Replay(recipe,catalog,tables);
            Check(repeat.Found && repeat.Steps[^1].State.Stats.SequenceEqual(normal.Stats),"Experimental rounding leaked into ordinary replay");
        });
        Run("MAG audit: bilingual model warnings travel with exported routes", () =>
        {
            Check(InitialMagSynchro==20,"Starting assumption changed without console evidence");
            foreach(bool french in new[]{true,false})
            {
                string transfer=Loc.T("Mag.TransferModelNotice",french);
                string start=string.Format(Loc.T("Mag.StartSyncModelNotice",french),InitialMagSynchro);
                Check(transfer.Contains("99/100") && start.Contains("20"),"Model caveat incomplete");
                Check(transfer!=Loc.T("Mag.TransferModelNotice",!french),"Transfer warning not localized");
                var report=new MagRouteReport("Sato",100,french);
                string output=report.ToText();
                Check(output.Contains(transfer) && output.Contains(start),"Route export lost model caveats");
            }
        });
    }
}
