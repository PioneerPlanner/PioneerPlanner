using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;
using Sim = PioneerPlanner.Services.TechniqueSimulation;

namespace PioneerPlanner.Views;

public partial class TechniqueEncyclopediaView
{
    private bool _syncing;
    private Sim.Profile[] _profiles=[];
    private EnemyCatalog? _monsters;
    private EnemyDefinition[] _targets=[];
    private TechniqueGuide.Boost[] _weapons=[], _shields=[];
    private int _simId=-1, _simLevel, _simEpisode;
    private string? _manualRes;
    private Guid? _lastCaster;
    private string _manualMst="1000";
    private static void Choices(ComboBox box,string[] values,int index)
    {
        if(box.ItemsSource is not string[] old || !old.SequenceEqual(values)) box.ItemsSource=values;
        if(box.SelectedIndex!=index) box.SelectedIndex=index;
    }
    private bool _loadError;
    private Sim.Profile? Profile => _profiles.ElementAtOrDefault(Caster.SelectedIndex-1);
    private string DifficultyName => EnemyCatalog.Difficulties[Math.Max(0,SimDifficulty.SelectedIndex)];
    private static Visibility V(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    internal void BindSimulation(IReadOnlyList<Character> roster,Func<EnemyCatalog> enemies)
    {
        Guid? id=Profile?.Id;
        _loadError=false;
        try { _monsters=enemies(); }
        catch(Exception ex) when (DataError(ex)) { _monsters=null; _loadError=true; }
        try { _profiles=Sim.Profiles(roster,System.IO.Path.Combine(AppContext.BaseDirectory,"Data")); }
        catch(Exception ex) when (DataError(ex)) { _profiles=[]; _loadError=true; }
        _syncing=true;
        Caster.ItemsSource=null;
        Caster.ItemsSource=_profiles.Select(x=>x.Name).Prepend("").ToArray();
        Caster.SelectedIndex=Array.FindIndex(_profiles,x=>x.Id==id)+1;
        _syncing=false;
        SyncSimulation();
    }
    private static bool DataError(Exception ex) => ex is System.IO.IOException or System.IO.InvalidDataException
        or System.Text.Json.JsonException or InvalidOperationException or UnauthorizedAccessException
        or FormatException or KeyNotFoundException or ArgumentException or OverflowException;

    private void InitSimulation()
    {
        SimMst.Text="1000"; SimExtra.Text="0"; SimResistance.Text="0";
        foreach(var box in new[]{Caster,SimLevel,SimDifficulty,SimEnemy,SimWeapon,SimShield})
            box.SelectionChanged+=(_,_)=>{if(!_syncing && _ready) SyncSimulation();};
        foreach(var field in new[]{SimPower,SimMst,SimResistance,SimExtra})
            field.TextChanged+=(_,_)=>{if(!_syncing && _ready) CalculateSimulation();};
        Neutral.Click+=(_,_)=>{
            if(Selected is not {} t) return;
            _syncing=true;
            SimPower.Text=Neutral.IsChecked==true?"":Sim.DefaultPower(t.Id,_simLevel)?.ToString()??"";
            _syncing=false;
            SyncSimulation();
        };
        SimCalculate.Click+=(_,_)=>{
            CalculateSimulation(true);
            SimCard.BringIntoView();
        };
        SimReset.Click+=(_,_)=>{
            _syncing=true;
            _simId=-1; _manualRes=null; _manualMst="1000"; _lastCaster=null; Neutral.IsChecked=false;
            Caster.SelectedIndex=SimEnemy.SelectedIndex=SimWeapon.SelectedIndex=SimShield.SelectedIndex=0;
            SimDifficulty.SelectedIndex=3;
            SimMst.Text="1000"; SimExtra.Text="0"; SimResistance.Text="0";
            _syncing=false;
            SyncSimulation();
        };
    }

    private void SyncSimulation()
    {
        if(Selected is not {} t || _syncing) return;
        _syncing=true;
        try
        {
            bool changed=_simId!=t.Id;
            bool hit=t.Id<=9, enemy=hit||t.Id==18, mst=hit||t.Id==15;
            string manual=L("Saisie manuelle","Manual input");
            CasterCaption.Text=L("Personnage · lecture seule","Character · read only");
            int caster=Math.Max(0,Caster.SelectedIndex);
            Choices(Caster,_profiles.Select(p=>p.Name).Prepend(manual).ToArray(),caster);
            string? cls=Profile?.ClassName??SelectedClass;
            int? cap=cls==null?t.MaxDiskLevel:_catalog.MaxLevel(t.Id,cls);
            bool newCaster=Profile?.Id!=_lastCaster;
            if(newCaster)
            {
                if(_lastCaster==null) _manualMst=SimMst.Text;
                _lastCaster=Profile?.Id;
                SimMst.Text=Profile==null?_manualMst:"0";
            }
            if(changed) Neutral.IsChecked=false;
            Neutral.Visibility=V(hit);
            NeutralText.Text=L("Utiliser les dégâts observés sans bonus à 0 % de résistance",
                "Use observed damage without bonuses at 0% resistance");
            bool neutral=hit && Neutral.IsChecked==true;
            int level=changed ? Math.Max(1,Math.Min(t.MaxDiskLevel,Target>0?Target:cap??t.MaxDiskLevel)) :
                Math.Max(1,SimLevel.SelectedIndex+1);
            int maximum=Math.Min(t.MaxDiskLevel,cap??t.MaxDiskLevel);
            level=Math.Min(level,maximum);
            SimCalculate.IsEnabled=maximum>0;
            SimLevelCaption.Text=L("Niveau simulé","Simulated level");
            Choices(SimLevel,Enumerable.Range(1,maximum).Select(n=>n.ToString()).ToArray(),level-1);
            SimLevel.IsEnabled=maximum>1;
            SimMstPanel.Visibility=V(mst&&!neutral);
            SimMstCaption.Text=Profile?.Mst is int m ? $"MST · {m} "+L("sur la fiche","on sheet")+" (+/−)" : "MST";
            if(changed || _simLevel!=level)
                SimPower.Text=neutral?"":Sim.DefaultPower(t.Id,level)?.ToString()??"";
            if(changed)
            {
                SimExtra.Text="0";
                _manualRes="0";
            }
            SimPowerCaption.Text=neutral?L("Dégâts observés","Observed damage"):t.Id==18?L("Chance avant EDK (%)","Chance before EDK (%)"):
                L("Puissance de base","Base power");
            SimExtraCaption.Text=L("Bonus de dégâts supplémentaire (%) · hors classe et objets sélectionnés",
                "Extra damage bonus (%) · excludes class and selected gear");
            SimDifficultyPanel.Visibility=SimEnemyPanel.Visibility=SimResistancePanel.Visibility=SimPowerPanel.Visibility=V(enemy);
            SimWeaponPanel.Visibility=SimShieldPanel.Visibility=SimExtraPanel.Visibility=V(hit);
            if(enemy)
            {
                SimDifficultyCaption.Text=Loc.T("Drops.Difficulty");
                int d=SimDifficulty.SelectedIndex;
                Choices(SimDifficulty,EnemyCatalog.Difficulties.Select(x=>Loc.T("Tech.Diff."+x)).ToArray(),d<0?3:d);
                SimEnemyCaption.Text=Loc.T("Enemies.Nav")+" · "+Loc.T("Drops.Episode")+" "+Episode+" · "+
                    Loc.T(ModeFilter.SelectedIndex==1?"Enemies.Online":"Enemies.Offline");
                var prior=_targets.ElementAtOrDefault(SimEnemy.SelectedIndex-1)?.Id;
                if(!SimResistance.IsReadOnly && !changed) _manualRes=SimResistance.Text;
                _targets=_monsters?.Browse(Episode,DifficultyName,null).ToArray()??[];
                int index=_simEpisode==Episode ? Array.FindIndex(_targets,x=>x.Id==prior)+1 : 0;
                Choices(SimEnemy,_targets.Select(x=>x.DisplayName(DifficultyName)).Prepend(manual).ToArray(),index);
                string key=TechniqueGuide.Resistance(t.Id);
                SimResistanceCaption.Text=key+" (%)";
                SimResistance.IsReadOnly=index>0;
                SimResistance.Text=index==0 ? _manualRes??"0" :
                    _monsters?.Value(_targets[index-1],Episode,EnemyCatalog.Modes[Math.Max(0,ModeFilter.SelectedIndex)],DifficultyName,key,true)?.ToString()??"?";
                _simEpisode=Episode;
            }
            if(hit)
            {
                TechniqueGuide.Boost[] Fill(ComboBox box,string category,TechniqueGuide.Boost[] old)
                {
                    var previous=changed?null:old.ElementAtOrDefault(box.SelectedIndex-1)?.Item.Id;
                    var options=(_guide?.Gear(t.Id)??[]).Where(b=>b.Item.Category==category&&!b.Pierce&&!b.Range && (cls==null || _guide?.Compatible(b.Item,cls)==true)).ToArray();
                    Choices(box,options.Select(b=>$"{b.Item.Name(Loc.Language=="fr")} (+{b.Percent} %)").Prepend(L("Aucun","None")).ToArray(),
                        Array.FindIndex(options,b=>b.Item.Id==previous)+1);
                    return options;
                }
                SimWeaponCaption.Text=L("Arme","Weapon");SimShieldCaption.Text=L("Bouclier","Shield");
                _weapons=Fill(SimWeapon,"weapon",_weapons);
                _shields=Fill(SimShield,"shield",_shields);
            }
            _simId=t.Id; _simLevel=level;
        }
        finally { _syncing=false; }
        CalculateSimulation();
    }

    private void CalculateSimulation(bool confirm=false)
    {
        if(Selected is not {} t) return;
        var profile=Profile;
        var cls=profile?.ClassName??SelectedClass;
        int n=_simLevel;
        bool estimate=t.Id<=9 && Neutral.IsChecked!=true && string.IsNullOrWhiteSpace(SimPower.Text)
            && Sim.DefaultPower(t.Id,n)==null && Sim.BurstPower(t.Id,n)!=null;
        SimCalculate.Content=L("Calculer","Calculate");
        SimResult.Text="—"; SimDetail.Text="";
        SimNote.Text=_loadError?L("Certaines données sont indisponibles. Utilise la saisie manuelle.","Some data is unavailable. Use manual input."):"";
        void Note(string s)=>SimNote.Text=(SimNote.Text+" "+s).Trim();
        if(cls!=null)
        {
            int? cap=_catalog.MaxLevel(t.Id,cls);
            if(cap==0 || cap<n)
            {
                SimDetail.Text=cls+" · "+Loc.T("Tech.Caps")+" · "+CapText(cap);
                Note(L("Ce niveau ne peut pas être appris par cette classe.","This class cannot learn this level."));
                return;
            }
            if(cap==null) Note(L("Plafond de classe inconnu.","Unknown class cap."));
        }
        bool Input(TextBox box,int min,int max,out int value)
        {
            if(int.TryParse(box.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out value)&&value>=min&&value<=max) return true;
            SimDetail.Text=System.Windows.Automation.AutomationProperties.GetName(box)+$" · {min} … {max}";
            return false;
        }
        int mst=0;
        if((t.Id<=9 && Neutral.IsChecked!=true)||t.Id==15)
        {
            if(profile!=null && profile.Mst==null){ Note(L("MST inconnu. Choisis la saisie manuelle.","Unknown MST. Select manual input."));return; }
            if(!Input(SimMst,profile==null?0:-9999,9999,out int change)) return;
            mst=(profile?.Mst??0)+change;
            if(mst<0||mst>9999){SimDetail.Text="MST · 0 … 9999"; return;}
        }
        var title=(confirm?"✓ ":"")+$"{t.Name} {n} · ";
        if(t.Id==15)
        {
            SimResult.Text=title+$"≈ +{Sim.Heal(n,mst)} HP";
            SimDetail.Text=$"MST {mst} · {50+5*(n-1)} + MST / 2";
            Note(L("Soin théorique avant la limite des HP manquants.","Estimated healing before the missing HP limit."));
            return;
        }
        if(t.Id is >=10 and <=13)
        {
            int duration=Sim.Seconds(n);
            SimResult.Text=title+$"≈ {duration/60} min {duration%60:00} s";
            SimDetail.Text=EffectSummary.Text;
            Note(L("Durée indicative selon une source communautaire GameCube. Intensité à confirmer.","Approximate duration from a GameCube community source. Strength unconfirmed."));
            return;
        }
        if(t.Id is 14 or 16 or 17)
        {
            SimResult.Text=title+EffectSummary.Text;
            SimDetail.Text=Mechanic.Text;
            Note(L("Fiche fonctionnelle uniquement.","Reference only."));
            return;
        }
        if(!Input(SimResistance,-100,255,out int res)) return;
        if(t.Id==18)
        {
            Note(L("Hypothèse manuelle · chance de base moins EDK, hors immunités spéciales. La chance de base par niveau reste à confirmer.",
                "Manual assumption · base chance minus EDK, excluding special immunities. Base chance by level is unconfirmed."));
            if(!Input(SimPower,0,100,out int chance)) return;
            SimResult.Text=title+$"≈ {Sim.Megid(chance,res)} %";
            SimDetail.Text=$"{chance} − {res} EDK";
            return;
        }
        if(!Input(SimExtra,0,500,out int extra))return;
        int innate=Sim.ClassPercent(t.Id,cls);
        int weapon=_weapons.ElementAtOrDefault(SimWeapon.SelectedIndex-1)?.Percent??0;
        int shield=_shields.ElementAtOrDefault(SimShield.SelectedIndex-1)?.Percent??0;
        int gear=weapon+shield;
        int total=innate+gear+extra;
        string factor=$"×{Sim.Factor(total,res):0.####}";
        string info=(Neutral.IsChecked==true?"":$"MST {mst} · ")+$"{cls??"—"} +{innate} % · {SimWeaponCaption.Text} +{weapon} % · {SimShieldCaption.Text} +{shield} % · Extra +{extra} % · "+$"Σ +{total} % · {TechniqueGuide.Resistance(t.Id)} {res} %";
        if(Neutral.IsChecked!=true) Note(L("Prérequis de niveau et de statistiques à vérifier. Le MST des équipements supplémentaires se saisit à part.",
            "Check level and stat requirements. Enter additional gear MST separately."));
        if(Neutral.IsChecked==true)
        {
            Note(L("Garde le même MST, la même technique et le même niveau. Le résultat dépend de l’arrondi de la mesure.",
                "Keep MST, technique and level unchanged. Measurement rounding affects this estimate."));
            if(!Input(SimPower,1,99999,out int observed)) return;
            SimResult.Text=title+$"≈ {decimal.Floor(observed*Sim.Factor(total,res))} "+L("dégâts (HP)","damage (HP)");
            SimDetail.Text=info+$"\n{observed} {factor}";
            return;
        }
        int power;
        if(estimate)
        {
            power=Sim.BurstPower(t.Id,n)!.Value;
            Note(L("Dégâts estimés à partir de données non validées sur GameCube. Pour une mesure en jeu, utilise les dégâts observés.",
                "Damage estimated using data not validated on GameCube. For in-game measurements, use observed damage."));
            if(!confirm)
            {
                SimResult.Text=title+L("Clique sur Calculer pour estimer les dégâts","Click Calculate to estimate damage");
                SimDetail.Text=info;
                return;
            }
            title+=L("Estimation · ","Estimate · ");
        }
        else if(string.IsNullOrWhiteSpace(SimPower.Text) && Sim.DefaultPower(t.Id,n) is int known) power=known;
        else if(!Input(SimPower,1,99999,out power)) return;
        SimResult.Text=title+$"≈ {Sim.Damage(mst,power,total,res)} "+L("dégâts (HP)","damage (HP)");
        SimDetail.Text=info+$"\n({mst} + {power}) / 5 {factor}";
        if(!estimate) Note(power==Sim.DefaultPower(t.Id,n)?L("Puissance issue d’un exemple GameCube communautaire.","Power from a GameCube community example."):L("Puissance saisie manuellement.","Manually supplied power."));
    }
}
