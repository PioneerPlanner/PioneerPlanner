using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

internal static partial class Program
{
    static void FinishingTests(JsonElement catalog)
    {
        Run("PB: labelled artwork and bilingual descriptions in saved ID order", () =>
        {
            string[] names = ["Farlla","Estlla","Golla","Pilla","Leilla","Mylla & Youlla"];
            // Manually matched on the labelled icon sheet. Do not regenerate on an art change.
            string[] expected = [
                "1AC173C82EDE7EE3F6B50E3072A78166F69673F03D4CED425E176B0676DF0293",
                "E2FB99409857275B9BC637AF65044CAC527212E3BD7D4410628690034180C445",
                "46B72086E74F828C3A17737C6544293232C229C1A1BCFC2D4A63F23BDF8E490C",
                "3212F1382BD2B28E675A4DE71B098AE7381A9E10DA5A74A44184C35B3CBDAA41",
                "EC72CD5B5A554B07B4B763BFBABDB1FB3B1465A92446EB352A1D692DB957567E",
                "B5EC4AC52D10F2D800BB2327CCCEFC358D952E184A3F9EA9F57A4D498EF57F3C"
            ];
            for(int i=0;i<names.Length;i++)
            {
                string key="Mag.PhotonBlast."+names[i].Replace(" & ","");
                Check(GameConstants.PhotonBlastNames[i]==names[i] &&
                    Loc.PhotonBlastDescription(i)==Loc.T(key) && Loc.T(key,true)!=Loc.T(key,false),key);
                var path=Path.Combine(AppContext.BaseDirectory,"Assets","PhotonBlasts",i+".png");
                Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))==expected[i],names[i]);
            }
        });
        Run("MAG: 66 portraits, PB codes and supported triggers", () =>
        {
            int[] standard=[255,0,3,2,5,2,3,2,1,2, 5,5,3,1,2,3,2,3,3,1,
                3,0,1,5,1,4,5,2,5,255, 5,0,3,255,255,1,1,2,5];
            for(int form=0;form<66;form++)
            {
                var id=$"02{form:X2}";
                var mag=catalog.GetProperty(id);
                var p=mag.GetProperty("parameters");
                Check(File.Exists(Path.Combine(AppContext.BaseDirectory,"Assets","Mags",id+".png")),id);
                Check(p.GetProperty("PhotonBlast").GetInt32()==(form<standard.Length?standard[form]:255),id+" PB");
                foreach(var field in new[]{"OnBoss","OnLowHP","OnDeath","OnPBFull"})
                    Check(p.GetProperty(field).GetInt32() is 0 or 4 or 6 or 7 or 8,id+" "+field);
            }
        });
        Run("MAG: no reserved form in current state or undo", () =>
        {
            InTemporaryRoster(root=>{
                var path=Path.Combine(root,"test.json");
                var bad=Fresh(); bad.Form=66;
                foreach(bool current in new[]{true,false})
                {
                    var save=new SavedMag {State=current?bad:Fresh(),Undo=[current?Fresh():bad],History=["test"]};
                    MagSaveService.Write(path,save);
                    Throws<InvalidDataException>(()=>MagSaveService.Read(path,catalog,"invalid"));
                }
            });
        });
        Run("MAG: GC rare forms for all 120 class and section pairs", () =>
        {
            // Column order Viridia, Greennill, Skyly. Remaining sections repeat in order.
            int[][] targets=[[57,58,58],[59,59,59],[57,58,58],[59,59,59],
                [61,61,61],[60,60,62],[61,61,61],[60,60,62],
                [65,65,65],[63,64,64],[65,65,65],[63,64,64]];
            int[][] stats=[[500,5000,4500,0],[500,4500,500,4500],[500,4500,5000,0]];
            var neutral=JsonSerializer.SerializeToElement(new {DEF=0,POW=0,DEX=0,MIND=0,IQ=0,Synchro=0});
            for(int c=0;c<12;c++)
            for(int section=0;section<10;section++)
            {
                var state=new MagSimulator{Form=5,Stats=(int[])stats[section%3].Clone(),PB=[0,3,5]};
                state.Feed(neutral,c/4,section,c%2==1,f=>catalog.GetProperty($"02{f:X2}").GetProperty("parameters").GetProperty("PhotonBlast").GetInt32());
                Check(state.Form==targets[c][section%3] && state.PB.SequenceEqual(new[]{0,3,5}),$"{c}/{section}");
            }
        });
    }
}
