using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal static class CharacterBuildPlanView
{
    private static Brush Paint(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    private static TextBlock Text(string text, string color = "#EAF4FF", double size = 13, bool bold = false) => new()
    { Text = text, Foreground = Paint(color), FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(3,3,3,3) };
    private static StackPanel Card(StackPanel host, string heading)
    {
        var body = new StackPanel(); body.Children.Add(Text(heading,"#63D8F0",15,true));
        host.Children.Add(new Border { Background=Paint("#192A3C"), CornerRadius=new CornerRadius(8), Padding=new Thickness(9), Margin=new Thickness(0,0,6,6), Child=body });
        return body;
    }
    internal static void Render(MainWindow owner, Character character, StackPanel panel, StackPanel actions)
    {
        panel.Children.Clear(); actions.Children.Clear();
        ComparedBuild? goal = null;
        var prepare = new Button { Content = Loc.T("Sheet.Prepare"), Margin = new Thickness(0,0,10,0),
            ToolTip = Loc.T("Sheet.PrepareHint") };
        ActionIcon.Apply(prepare, "IconRun", "PioneerPrimary");
        prepare.Click += (_,_) => owner.PrepareOptimizer(character,goal);
        actions.Children.Add(prepare);
        if (string.IsNullOrEmpty(character.TargetBuild)) { panel.Children.Add(Text(Loc.T("TargetBuild.Empty"))); return; }
        var remove = new Button { Content=Loc.T("TargetBuild.Remove") };
        ActionIcon.Apply(remove, "IconDelete", "PioneerDanger");
        remove.Click += (_,_) => {
            var expectedGoal = character.TargetBuild;
            if (MessageBox.Show(owner,Loc.T("TargetBuild.RemoveConfirm"),Loc.T("TargetBuild.Title"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            try {
                var service = owner.Characters; var all = service.LoadCharacters();
                var stored = all.Single(c=>c.Id==character.Id);
                if (stored.TargetBuild != expectedGoal) throw new InvalidOperationException(Loc.T("Save.Conflict"));
                stored.TargetBuild=null; service.SaveCharacters(all); character.TargetBuild=null;
                Render(owner,character,panel,actions); owner.RefreshCharacters();
            } catch(Exception ex) { MessageBox.Show(owner,Loc.T("L100")+ex.Message); }
        };
        actions.Children.Add(remove);
        try
        {
            using var classesDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","characters.json")));
            using var itemsDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","items_catalog.json")));
            var classes = classesDoc.RootElement.GetProperty("classes");
            var units = OptimizerUnits.Load(itemsDoc.RootElement.GetProperty("items"),Loc.Language);
            var entry = OptimizerBuildFiles.Deserialize(character.TargetBuild,classes,units);
            if (!CharacterBuildPlan.MatchesCharacter(character,entry)) throw new InvalidDataException("Character identity changed.");
            var b=entry.Build; var c=entry.Constraints;
            panel.Children.Add(Text(Loc.F("TargetBuild.Level",c.Request.TargetLevel,Loc.T("Optimizer.Mode."+c.Mode)),"#63D8F0",19,true));
            var review = CharacterBuildPlan.Review(character,entry);
            var actual = review.Actual;
            var target = review.Target;
            string[] names={"Power","Mind","Defense","Evade","Luck","HP","TP"};
            bool stale = review.NeedsReview;
            if (stale)
            {
                var reasons = new List<string>();
                if (review.HasExcess)
                    reasons.Add(Loc.F("Sheet.Over",string.Join(" · ",names.Select((name,i) =>
                        actual[i] > target[i] ? $"{name} +{actual[i]-target[i]}" : null).Where(s => s != null))));
                if (review.PastLevel) reasons.Add(Loc.F("Sheet.Level",character.Level,c.Request.TargetLevel));
                if (review.MagChanged) reasons.Add(Loc.T("Sheet.Mag"));
                if (review.CurrentBudget == null) reasons.Add(Loc.T("Sheet.InvalidBudget"));
                var message = new StackPanel();
                message.Children.Add(Text(Loc.T("Sheet.Review"),"#FFBD88",15,true));
                message.Children.Add(Text(string.Join("  ",reasons),"#FFE3CF"));
                panel.Children.Add(new Border { Background=Paint("#392C2A"), CornerRadius=new CornerRadius(8),
                    Padding=new Thickness(9,5,9,5), Margin=new Thickness(0,4,6,6), Child=message });
            }
            else panel.Children.Add(Text(Loc.T("TargetBuild.Hint"),"#9CB5CB",12));
            if (review.CurrentBudget is { } currentBudget)
            {
                string saved = Loc.F("Sheet.Budget",currentBudget.CommonUsed,currentBudget.CommonLimit,
                    currentBudget.CommonRemaining,currentBudget.HpRemaining);
                if (!MaterialInference.IsAndroid(character.ClassName)) saved += Loc.F("Sheet.Tp",currentBudget.TpRemaining);
                panel.Children.Add(Text(saved,"#63D8F0",14,true));
            }
            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            panel.Children.Add(split);
            var left=new StackPanel(); var right=new StackPanel(); Grid.SetColumn(right,1); split.Children.Add(left); split.Children.Add(right);
            var material=Card(left,Loc.T("L062"));
            var table=new Grid(); foreach(double width in new[]{1.5,1.0,1.0,1.2}) table.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,GridUnitType.Star)});
            void Row(params string[] values) {
                int row=table.RowDefinitions.Count; table.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                for(int i=0;i<values.Length;i++)
                {
                    string color = row==0?"#9CB5CB":i==3&&values[i].StartsWith("+")?"#FF9999":i==3?"#63D8F0":"#EAF4FF";
                    var t=Text(values[i],color,12,row==0); Grid.SetRow(t,row);Grid.SetColumn(t,i);table.Children.Add(t);
                }
            }
            Row(Loc.T("TargetBuild.Material"),Loc.T("L072"),Loc.T("TargetBuild.Target"),Loc.T(stale ? "Sheet.Excess" : "TargetBuild.Remaining"));
            for(int i=0;i<7;i++) {
                if(MaterialInference.IsAndroid(character.ClassName)&&(i==1||i==6)) continue;
                int diff=target[i]-actual[i]; Row(names[i],actual[i].ToString(),target[i].ToString(),diff<0 ? "+"+(-diff) : review.ToUse(i)?.ToString() ?? "—");
            }
            material.Children.Add(table);
            if (!stale) material.Children.Add(Text(Loc.F("Optimizer.ResultBudget",entry.Budget.CommonUsed,entry.Budget.CommonLimit,entry.Budget.CommonRemaining,entry.Budget.HpRemaining,entry.Budget.TpRemaining),"#9CB5CB",12));
            var mag=Card(right,Loc.T(stale ? "Sheet.OldMag" : "TargetBuild.MagTarget"));
            string[] rare={"Deva","Rati","Savitri","Rukmin","Pushan","Diwari","Sato","Bhima","Nidra"};
            if (b.RequiredMagForm is int form) mag.Children.Add(Text(rare[form-GameConstants.FirstRareForm],"#63D8F0",15,true));
            void MagRow(string label,int[] values) {
                mag.Children.Add(Text(label,"#9CB5CB",12)); var t=Text("");
                for(int i=0;i<4;i++){ if(i>0)t.Inlines.Add(" · "); t.Inlines.Add(new System.Windows.Documents.Run($"{GameConstants.StatKeys[i]} {values[i]}"){Foreground=Paint(GameConstants.StatColors[i])}); } mag.Children.Add(t);
            }
            MagRow(Loc.T("TargetBuild.MagActual"),new[]{character.MagDef,character.MagPow,character.MagDex,character.MagMind});
            MagRow(Loc.T("TargetBuild.Target"),new[]{b.Mag.Def,b.Mag.Pow,b.Mag.Dex,b.Mag.Mind});
            var equipment=Card(right,Loc.T(stale ? "Sheet.OldUnits" : "Optimizer.BuildUnits"));
            var equipped=(character.UnitIds??Array.Empty<string>()).Where(x=>!string.IsNullOrEmpty(x)).ToList();
            foreach(var id in b.UnitSlots) {
                if(string.IsNullOrEmpty(id)){equipment.Children.Add(Text(Loc.T("Optimizer.FreeSlot"),"#9CB5CB"));continue;}
                bool found=equipped.Remove(id); equipment.Children.Add(Text(units[id].Name+" — "+Loc.T(found?"TargetBuild.Equipped":stale?"Sheet.Missing":"TargetBuild.ToObtain"),found?"#65E0B1":"#EAF4FF"));
            }

            var stats=Card(left,Loc.T(stale ? "Sheet.OldStats" : "TargetBuild.GoalStats"));
            var vitalReferences = CharacterVitalReferences.ForClass(classes, character.ClassName);
            bool android = MaterialInference.IsAndroid(character.ClassName);
            var projection = new Grid { Margin = new Thickness(0,4,0,0) };
            foreach (double width in new[] { 0.9, 1.15, 1.0, 0.95 })
                projection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            void ProjectionRow(bool header, string[] values, string accent)
            {
                int row = projection.RowDefinitions.Count;
                projection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var stripe = new Border
                {
                    Background = Paint(header ? "#20394D" : row % 2 == 0 ? "#1B3144" : "#16283A"),
                    CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(0,0,0,3)
                };
                Grid.SetRow(stripe, row); Grid.SetColumnSpan(stripe, 4); projection.Children.Add(stripe);
                for (int i = 0; i < values.Length; i++)
                {
                    string color = header ? "#9CB5CB"
                        : i == 0 ? accent
                        : i == 1 ? "#EAF4FF"
                        : i == 2 ? (values[2].EndsWith("*", StringComparison.Ordinal) ? "#9CB5CB" : "#F3D54E")
                        : values[3] == "—" ? "#63D8F0" : "#FF9999";
                    var cell = Text(values[i], color, 12, header || i == 0 || i == 1);
                    cell.Margin = new Thickness(8,4,8,4);
                    Grid.SetRow(cell, row); Grid.SetColumn(cell, i); projection.Children.Add(cell);
                }
            }
            ProjectionRow(true, new[] { "Stat", Loc.T("Sheet.Projected"), Loc.T("Character.MaxReference"), Loc.T("Optimizer.Wasted") }, "#EAF4FF");
            foreach (var r in b.Rows)
            {
                bool unavailable = android && (r.Stat == "MST" || r.Stat == "TP");
                int? reference = r.Stat == "HP" ? vitalReferences.HP : r.Stat == "TP" ? vitalReferences.TP : null;
                string capOrReference = r.Cap.HasValue ? r.Cap.Value.ToString("0.#") : reference.HasValue ? reference.Value + "*" : "—";
                string current = unavailable ? "—" : r.Effective.ToString("0.#");
                string wasted = unavailable ? "—" : r.Excess > 0 ? "+" + r.Excess.ToString("0.#") : "—";
                string accent = r.Excess > 0 ? "#FF9999" : r.Cap.HasValue && r.Effective == r.Cap.Value && !unavailable ? "#65E0B1" : "#63D8F0";
                ProjectionRow(false, new[] { r.Stat, current, unavailable ? "—" : capOrReference, wasted }, accent);
            }
            stats.Children.Add(projection);
            stats.Children.Add(Text(Loc.T("Character.MaxHpTpInfo"),"#9CB5CB",11));

            if (!stale && c.KeepMag) mag.Children.Add(Text(Loc.T("Optimizer.LockedRouteInfo"),"#9CB5CB",12));
            if (!stale && OptimizerMags.CanPlanNew(c,b.Mag)) {
                var transfers=new CheckBox{Content=Loc.T("Mag.AllowTransfers"),IsChecked=true,Foreground=Paint("#EAF4FF"),Margin=new Thickness(0,3,0,3)};
                if(b.RequiredMagForm.HasValue)mag.Children.Add(transfers);
                var route=new Button{Content=Loc.T("Optimizer.PlanMag"),Margin=new Thickness(0,4,0,0)};
                route.Click+=(_,_)=>{try {owner.OpenRoute(owner,character.ClassName,character.SectionId,new[]{b.Mag.Def,b.Mag.Pow,b.Mag.Dex,b.Mag.Mind},b.RequiredMagForm,transfers.IsChecked==true);}catch(Exception ex){MessageBox.Show(owner,Loc.T("L100")+ex.Message);}};
                mag.Children.Add(route);
            }
            goal = entry;
        }
        catch(Exception ex) { panel.Children.Clear(); panel.Children.Add(Text(Loc.T("TargetBuild.Invalid"),"#FF9999")); panel.Children.Add(Text(ex.Message,"#9CB5CB",12)); }
    }
}
