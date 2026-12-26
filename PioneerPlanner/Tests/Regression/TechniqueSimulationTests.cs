using PioneerPlanner.Services;
using PioneerPlanner.Models;
using Sim=PioneerPlanner.Services.TechniqueSimulation;
internal static partial class Program
{
    static void TechniqueSimulationTests(string data)
    {
        Run("Simulator: explicit reference boundaries and damage",()=>{
            for(int id=0;id<10;id++)
                for(int level=1;level<=30;level++)
                    Check(Sim.DefaultPower(id,level)==(id==0 && level==30 ? 1800 : (int?)null),
                        $"Unexpected GameCube power for {id} / {level}");
            for(int id=0;id<10;id++)
                for(int level=1;level<=30;level++)
                    Check(Sim.BurstPower(id,level) is >0,"Fallback range");
            Check(Sim.BurstPower(0,15)==810 && Sim.BurstPower(0,16)==890 && Sim.BurstPower(9,30)==3140,"Fallback reference");
            Check(Sim.BurstPower(-1,15)==null && Sim.BurstPower(10,15)==null && Sim.BurstPower(0,0)==null && Sim.BurstPower(0,31)==null,"Fallback boundaries");
            Check(Sim.Damage(1000,810,0,20)==289 && Sim.Damage(1000,810,30,20)==376,"Class impact");
        });
        Run("Simulator: innate bonuses across twelve classes",()=>{
            string[] names=["HUmar","HUnewearl","HUcast","HUcaseal","RAmar","RAmarl","RAcast","RAcaseal","FOmar","FOmarl","FOnewm","FOnewearl"];
            string[] ids=["","","","","","","","","1479","9","124578","036"];
            for(int i=0;i<12;i++)
            for(int j=0;j<10;j++)
                Check(Sim.ClassPercent(j,names[i])==(ids[i].Contains(j.ToString())?(i==9?50:30):0),names[i]+j);
        });
        Run("Simulator: attack damage, additive buffs, resistances and power scope",()=>{
            Check(Sim.Damage(1400,1800,0,0)==640 && Sim.Damage(1400,1800,100,20)==1024,"Foie reference");
            Check(Sim.Damage(1400,1800,30,100)==0 && Sim.Damage(1400,1800,30,120)==0,"Immune");
            Check(Sim.Damage(101,100,0,-10)==44,"Weakness");
            Check(Sim.DefaultPower(0,30)==1800 && Sim.DefaultPower(1,30)==null && Sim.DefaultPower(0,29)==null,"Unknown power");
            Check(Sim.ClassPercent(9,"FOmarl")==50 && Sim.ClassPercent(0,"FOnewearl")==30 && Sim.ClassPercent(3,"FOnewm")==0,"Class");
        });
        Run("Simulator: healing, support and conditional Megid bounds",()=>{
            Check(Sim.Heal(1,100)==100 && Sim.Heal(30,1001)==695,"Resta");
            Check(Sim.Seconds(1)==40 && Sim.Seconds(30)==330,"Duration");
            Check(Sim.Megid(80,35)==45 && Sim.Megid(10,80)==0 && Sim.Megid(100,-10)==100,"EDK");
        });
        Run("Simulator: immutable saved caster, materials, Mag and units",()=>{
            var c=new Character{ClassName="FOnewearl",Level=1};
            int? Read()=>Sim.Profiles([c],data).Single().Mst;
            int? natural=Read();
            c.MagMind=10;c.MindMaterials=3;
            Check(natural>0 && Read()==natural+26,"MST profile");
            c.UnitIds[0]="010307";
            Check(Read()==natural+66,"God/Mind");
            c.UnitIds[0]="invalid";
            Check(Read()==null && c.UnitIds[0]=="invalid","Unknown unit");
        });
    }
}
