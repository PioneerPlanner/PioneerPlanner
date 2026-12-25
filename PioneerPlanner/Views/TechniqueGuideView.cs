using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

public partial class TechniqueEncyclopediaView
{
    private static string L(string fr,string en) => Loc.Language=="fr" ? fr : en;

    private void RenderGuide(TechniqueDefinition t)
    {
        bool fr = Loc.Language=="fr";
        string resistance = TechniqueGuide.Resistance(t.Id);
        EffectSummary.Text = t.Id switch
        {
            0 or 6 or 9 => L("Une cible","Single target"),
            1 => L("Flammes autour du lanceur","Flames around the caster"),
            2 => L("Zone autour de la cible","Area around the target"),
            3 => L("Ligne traversante","Piercing line"),
            4 => L("Zone frontale","Frontal area"),
            5 or 8 => L("Zone autour du lanceur","Area around the caster"),
            7 => L("Éclair en chaîne","Chain lightning"),
            10 => L("Alliés · DFP ↑","Allies · DFP ↑"),
            11 => L("Ennemis · ATP ↓","Enemies · ATP ↓"),
            12 => L("Ennemis · DFP ↓","Enemies · DFP ↓"),
            13 => L("Alliés · ATP ↑","Allies · ATP ↑"),
            14 => L("Portail · Pioneer 2","Portal · Pioneer 2"),
            15 => L("Soin · HP","Healing · HP"),
            16 => L("Guérison des altérations","Status recovery"),
            17 => L("Résurrection · Alliés","Revival · Allies"),
            18 => L("Mort instantanée","Instant death"),
            _ => t.Name
        };
        if (resistance.Length>0) EffectSummary.Text += L("   ·   Résistance adverse ","   ·   Target resistance ")+resistance;
        Mechanic.Text = t.Id switch
        {
            <=9 => L("Dégâts théoriques ≈ (puissance + MST) ÷ 5 × (1 + bonus cumulés / 100) × (1 − résistance / 100).",
                "Estimated damage ≈ (power + MST) ÷ 5 × (1 + total bonuses / 100) × (1 − resistance / 100).")
                + (t.Id==0 ? L("\nExemple communautaire GC au niv. 30 · puissance 1 800 et MST 1 400 donnent 640 dégâts avant bonus et résistance.",
                "\nGC community example at Lv. 30 · 1,800 power and 1,400 MST give 640 damage before bonuses and resistance.") : ""),
            10 or 13 => L("À lancer avant le combat. Le niveau augmente la durée et l’efficacité du renforcement.",
                "Cast before combat. Higher levels increase buff strength and duration."),
            11 or 12 => L("À lancer à proximité des adversaires. Une nouvelle vague doit être ciblée à son tour.",
                "Cast near enemies. Cast again when a new wave arrives."),
            14 => L("Utilise le portail sur Pioneer 2 pour revenir dans la zone de départ si la quête le permet.",
                "Use the portal on Pioneer 2 to return to the original area where the quest permits it."),
            15 => L("Les HP restaurés dépendent du MST et du niveau. Un bonus de portée permet de soigner plus loin.",
                "Healing depends on MST and level. A range boost lets you heal from farther away."),
            16 => L("Les niveaux supérieurs soignent davantage de types d’altérations. Vérifie la limite de ta classe.",
                "Higher levels cure more types of status ailments. Check your class cap."),
            17 => L("Nécessite un autre joueur à terre. Pour ta propre résurrection, prévois une Scape Doll.",
                "Requires another fallen player. Carry a Scape Doll for your own revival."),
            _ => L("Plus l’EDK est élevée, moins Megid a de chances de réussir. La perforation permet de toucher plusieurs ennemis alignés.",
                "Higher EDK lowers the success chance. Piercing lets Megid reach multiple enemies in a line.")
        };
        ClassBoost.Text = TechniqueGuide.ClassBonus(t.Id,fr);
        Gear.Children.Clear();
        if (_guide!=null)
        foreach (var b in _guide.Gear(t.Id).OrderBy(x=>x.Item.Category).ThenByDescending(x=>x.Percent))
        {
            string effect = b.Pierce ? L("Perforation","Piercing") :
                $"+{b.Percent} % " + (b.Range ? L("portée","range") : L("dégâts","damage"));
            var button = new Button { Content = Label(b.Item.Name(fr)+"   ·   "+effect,Accent,13,true),
                Tag = b.Item.Id, Margin = new Thickness(0,0,0,5), HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(10,7,10,7), ToolTip = b.Item.Id };
            button.Click += (_,_)=>ItemRequested?.Invoke(b.Item.Id);
            Gear.Children.Add(button);
        }
        if (Gear.Children.Count==0) Gear.Children.Add(Label(_guide==null ? L("Catalogue indisponible.","Catalog unavailable.") :
            L("Aucun bonus direct répertorié.","No direct boost listed."),Muted,13));
        RenderLevels(t);
    }

    private void RenderLevels(TechniqueDefinition t)
    {
        Levels.Children.Clear();
        void Row(bool heading,params string[] values)
        {
            var grid = new Grid { Background = heading ? ActiveBg : CellBg, Margin = new Thickness(0,0,0,2) };
            for (int i=0;i<values.Length;i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i==2?1.6:1,GridUnitType.Star) });
                var cell = Label(values[i],heading?TextColor:i==0?Accent:Green,12,heading||i==0);
                cell.Margin=new Thickness(4,6,4,6);
                cell.TextAlignment=TextAlignment.Center;
                Grid.SetColumn(cell,i);
                grid.Children.Add(cell);
            }
            Levels.Children.Add(grid);
        }
        Row(true,L("Niv. disque","Disk Lv."),"Classes",L("Boutique · niv. perso","Shop · player Lv."),"Meseta");
        var caps = GameConstants.Classes.Select(c=>_catalog.MaxLevel(t.Id,c)).ToArray();
        for (int level=1;level<=t.MaxDiskLevel;level++)
        {
            if (Target>0 && Target!=level) continue;
            var bands = _guide?.Bands(t.DiskId,level);
            string missing = _guide?.ShopKnown==true ? "—" : "?";
            Row(false,level.ToString(),caps.Any(x=>x==null)?"?":$"{caps.Count(x=>x>=level)}/{caps.Length}",
                bands??missing,_guide?.Price(t.DiskId,level)?.ToString("N0")??(bands==null?missing:"?"));
        }
    }
}
