using PioneerPlanner.Localization;
using System;
using System.IO;
using System.Collections.Generic;
using PioneerPlanner.Services;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PioneerPlanner.Models;

namespace PioneerPlanner.Views
{
    internal sealed class CharacterSheetView : UserControl
    {
        private readonly MainWindow shell;
        private readonly Character character;
        private readonly Action redraw;
        private readonly TabControl tabs;
        private TextBox[] materialFields = [], magFields = [];
        private ComboBox[] unitBoxes = [];
        internal string CharacterName => character.Name;

        // Carry even incomplete edits across translation. Unit labels and their
        // sort order may change, so restore by canonical value.
        internal CharacterSheetView Translated()
        {
            var next = new CharacterSheetView(shell, character);
            for (int i=0; i<materialFields.Length; i++) next.materialFields[i].Text = materialFields[i].Text;
            for (int i=0; i<magFields.Length; i++) next.magFields[i].Text = magFields[i].Text;
            for (int i=0; i<unitBoxes.Length; i++) next.unitBoxes[i].SelectedValue = unitBoxes[i].SelectedValue;
            next.tabs.SelectedIndex = tabs.SelectedIndex;
            return next;
        }

        private Func<bool> gearChanged = () => false, materialsChanged = () => false;
        internal bool HasDraft => gearChanged() || materialsChanged();

        internal void SyncGoal(string? goal)
        {
            if (character.TargetBuild == goal) return;
            character.TargetBuild = goal;
            redraw();
        }

        internal CharacterSheetView(MainWindow shell, Character character)
        {
            this.shell = shell;
            this.character = character;
            FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
            Background = new SolidColorBrush(Color.FromRgb(11,18,32));
            Foreground = Brushes.White;
            var root = new DockPanel { Margin = new Thickness(20) };
            Content = root;
            var header = new StackPanel { Margin = new Thickness(0,0,0,12) };
            header.Children.Add(new TextBlock { Text = character.Name, FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = Accent });
            header.Children.Add(Identity(character));
            var heading = new DockPanel();
            var back = new Button { Content = Loc.T("Nav.Back"), VerticalAlignment = VerticalAlignment.Top };
            ActionIcon.Apply(back, "IconBack");
            back.Click += (_, _) => shell.ShowRoster();
            DockPanel.SetDock(back, Dock.Right);
            heading.Children.Add(back);
            heading.Children.Add(header);
            DockPanel.SetDock(heading, Dock.Top); root.Children.Add(heading);
            tabs = new TabControl { Background = Paint(20,34,52), BorderBrush = Paint(43,65,86), Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            IntegratedTabs.Apply(tabs);
            root.Children.Add(tabs);
            var general = new StackPanel { Margin = new Thickness(16) };
            var materials = new StackPanel { Margin = new Thickness(12) };
            var gear = new StackPanel { Margin = new Thickness(12) };
            var goal = new StackPanel { Margin = new Thickness(12) };
            var goalActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var goalTab = SheetTab(Loc.T("TargetBuild.Title"), goal, goalActions);
            var materialActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var gearActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            tabs.Items.Add(SheetTab(Loc.T("L061"), general));
            tabs.Items.Add(SheetTab(Loc.T("L062"), materials, materialActions));
            tabs.Items.Add(SheetTab(Loc.T("L063"), gear, gearActions));
            tabs.Items.Add(goalTab);
            var units = new List<UnitOption> { new UnitOption("", Loc.T("L064"),  -1, 0) };
            try {
                using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "items_catalog.json")));
                foreach (var item in catalog.RootElement.GetProperty("items").EnumerateObject()) {
                    var v = item.Value;
                    if (v.GetProperty("category").GetString() != "unit") continue;
                    var names = v.GetProperty("name");
                    var name = names.TryGetProperty(Loc.Language, out var localized) ? localized.GetString() : null;
                    if (string.IsNullOrWhiteSpace(name) || name == "????") name = names.GetProperty("en").GetString() ?? item.Name;
                    if (name == "????") continue;
                    var a = v.GetProperty("parameters");
                    units.Add(new UnitOption(item.Name, name, a.GetProperty("Stat").GetInt32(), a.GetProperty("StatAmount").GetInt32()));
                }
            } catch (Exception ex) { MessageBox.Show(shell, Loc.T("L065") + ex.Message); }
            // Match the optimizer's alphabetical order, preserving the free slot first.
            // Order by the displayed (localized) name, never by the persisted code.
            units = units.Take(1).Concat(units.Skip(1).OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase)).ToList();
            // The sheet's class and level are fixed until the identity editor replaces it.
            // Retain one class so edits, saves and import share the same reference values.
            using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","characters.json")));
            var classEntry = source.RootElement.GetProperty("classes").EnumerateArray().FirstOrDefault(c => c.GetProperty("class").GetString() == character.ClassName);
            if (classEntry.ValueKind == JsonValueKind.Undefined) throw new InvalidDataException(Loc.T("L066"));
            var cls = classEntry.Clone();
            var lvl = cls.GetProperty("levels").EnumerateArray().FirstOrDefault(l => l.GetProperty("level").GetInt32() == character.Level);
            if (lvl.ValueKind == JsonValueKind.Undefined || !lvl.TryGetProperty("statsDisplay",out var natural))
                throw new InvalidDataException(Loc.T("L067"));
            var caps = cls.GetProperty("maxStatsDisplay");
            void Refresh()
            {
                general.Children.Clear();
                CharacterBuildPlanView.Render(shell, character, goal, goalActions);
                void Add(string text, int size = 14) => general.Children.Add(new TextBlock { Text = text, FontSize = size, Foreground = Brushes.White, Margin = new Thickness(0,5,0,5), TextWrapping = TextWrapping.Wrap });
                // The dashboard is a presentation of the existing calculation, not a new stat engine.
                var overview = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0,0,0,8) };
                void Summary(string label, string value, string detail, Brush color)
                {
                    var content = new StackPanel();
                    content.Children.Add(new TextBlock { Text = label, Foreground = Paint(160,182,204), FontSize = 12, TextWrapping = TextWrapping.Wrap });
                    content.Children.Add(new TextBlock { Text = value, Foreground = color, FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,2,0,2), TextWrapping = TextWrapping.Wrap });
                    content.Children.Add(new TextBlock { Text = detail, Foreground = Paint(160,182,204), FontSize = 12, TextWrapping = TextWrapping.Wrap });
                    overview.Children.Add(new Border { Background = Paint(25,42,60), CornerRadius = new CornerRadius(8), Padding = new Thickness(10,8,10,8), Margin = new Thickness(0,0,6,0), Child = content });
                }
                int used = MaterialInference.Read(character).Take(5).Sum();
                int limit = MaterialInference.CommonLimit(character.ClassName);
                int magLevel = character.MagDef + character.MagPow + character.MagDex + character.MagMind;
                Summary(Loc.T("Character.Experience"), lvl.GetProperty("exp").GetInt64().ToString("N0"), character.Level == 200 ? Loc.T("L068") : Loc.F("L047", lvl.GetProperty("expToNext").GetInt64()), Accent);
                Summary(Loc.T("Character.CommonMaterials"), $"{used}/{limit}", Loc.F(used > limit ? "Character.OverBudget" : "L056", Math.Abs(limit-used)), used > limit ? Brushes.Salmon : Accent);
                Summary(Loc.T("Character.MagLevel"), $"{magLevel}/200", Loc.F("Character.UnitsEquipped", (character.UnitIds ?? Array.Empty<string>()).Take(4).Count(x => !string.IsNullOrEmpty(x))), Accent);
                general.Children.Add(overview);
                Add(Loc.T("L069"), 17);
                var grid = new Grid { Margin = new Thickness(0,3,0,6) };
                foreach (double width in new[] { .75, .9, .8, .8, .8, 1.15, 1.05, 2.15 })
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
                void Row(double excess, bool hardCap, double current, int? target, params string[] cells)
                {
                    int r = grid.RowDefinitions.Count;
                    bool heading = r == 0;
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var stripe = new Border { Background = heading ? Paint(31,52,72) : r % 2 == 0 ? Paint(25,42,60) : Paint(20,34,52), CornerRadius = new CornerRadius(5) };
                    Grid.SetRow(stripe,r); Grid.SetColumnSpan(stripe,8); grid.Children.Add(stripe);
                    bool capped = hardCap && target.HasValue && current >= target.Value;
                    Brush state = excess > 0 ? Brushes.Salmon : capped ? Brushes.Gold : Accent;
                    for (int j=0; j<cells.Length; j++)
                    {
                        var t = new TextBlock { Text = cells[j], Foreground = heading ? Paint(190,207,224) : j==5 ? state : j==6 ? (hardCap ? Brushes.Gold : Paint(160,182,204)) : Brushes.White,
                            Margin = new Thickness(6,7,3,7), TextWrapping = TextWrapping.Wrap, FontSize = heading ? 12 : 13, VerticalAlignment = VerticalAlignment.Center,
                            FontWeight = heading || j==0 || j==5 ? FontWeights.SemiBold : FontWeights.Normal };
                        if (j==5 && excess>0) { t.Text += $" (+{excess:0.#})"; t.ToolTip = Loc.F("L048",excess); }
                        Grid.SetRow(t,r); Grid.SetColumn(t,j); grid.Children.Add(t);
                    }
                    if (heading) return;
                    var progressCell = new StackPanel { Margin = new Thickness(6,4,8,4), VerticalAlignment = VerticalAlignment.Center };
                    if (target.HasValue && target.Value > 0)
                    {
                        double remaining = Math.Max(0,target.Value-current);
                        var bar = new Grid { Height = 6, Margin = new Thickness(0,0,0,3) };
                        double ratio = Math.Clamp(current / target.Value, 0, 1);
                        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio,GridUnitType.Star) });
                        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1-ratio,GridUnitType.Star) });
                        var track = new Border { Background = Paint(48,65,84), CornerRadius = new CornerRadius(3) }; Grid.SetColumnSpan(track,2); bar.Children.Add(track);
                        bar.Children.Add(new Border { Background = state, CornerRadius = new CornerRadius(3) });
                        progressCell.Children.Add(bar);
                        string label = excess > 0 ? Loc.F("Character.ExcessPoints",excess) : hardCap && capped ? Loc.T("Character.CapReached") : remaining>0 ? Loc.F(hardCap ? "Character.PointsRemaining" : "Character.ToReference",remaining) : Loc.T("Character.ReferenceReached");
                        progressCell.Children.Add(new TextBlock { Text = label, Foreground = state, FontSize = 12, TextWrapping = TextWrapping.Wrap });
                    }
                    else progressCell.Children.Add(new TextBlock { Text = "—", Foreground = Paint(160,182,204), FontSize = 12 });
                    Grid.SetRow(progressCell,r); Grid.SetColumn(progressCell,7); grid.Children.Add(progressCell);
                }
                Row(0,false,0,null,"Stat",Loc.T("L070"),"Mat.","Mag",Loc.T("L071"),Loc.T("L072"),Loc.T("Character.MaxReference"),Loc.T("Character.Progress"));
                bool android = new[] { "HUcast", "HUcaseal", "RAcast", "RAcaseal" }.Contains(character.ClassName);
                int mst = Math.Min(caps.GetProperty("MST").GetInt32(), natural.GetProperty("MST").GetInt32()+ (android ? 0 : 2*character.MindMaterials));
                string[] keys={"ATP","DFP","MST","ATA","EVP","LCK","HP","TP"};
                int[] bonuses={2*character.PowerMaterials,2*character.DefenseMaterials,android?0:2*character.MindMaterials,0,2*character.EvadeMaterials,2*character.LuckMaterials,2*character.HpMaterials,0};
                double[] mag = {2*character.MagPow,character.MagDef,android?0:2*character.MagMind,character.MagDex/2.0,0,0,0,0};
                double[] ub = new double[8];
                foreach (var id in character.UnitIds ?? new string[0]) {
                    var u = units.FirstOrDefault(x => x.Id == id); if (u == null) continue;
                    int[] map = {0,2,3,4,6,7,1,5};
                    if (u.Stat >= 0 && u.Stat < 8) ub[map[u.Stat]] += u.Amount;
                    if (u.Stat == 8) { foreach (int j in new[]{0,1,2,4,5}) ub[j]+=u.Amount; ub[3]+=u.Amount/10.0; }
                }
                if(android) { ub[2]=0; ub[7]=0; }
                double mstWithGear = Math.Min(caps.GetProperty("MST").GetInt32(), mst+mag[2]+ub[2]);
                var vitalReferences = CharacterVitalReferences.ForClass(cls);
                for(int i=0;i<keys.Length;i++) {
                    string key=keys[i]; int n=natural.GetProperty(key).GetInt32();
                    bool hasHardCap=i<6 && caps.TryGetProperty(key,out _);
                    double current=n+bonuses[i]+mag[i]+ub[i];
                    double excess = hasHardCap ? Math.Max(0,current-caps.GetProperty(key).GetInt32()) : 0;
                    if(hasHardCap) current=Math.Min(current,caps.GetProperty(key).GetInt32());
                    if(key=="TP") { double factor=character.ClassName.StartsWith("FO")?1.5:1.0; bonuses[i]=android?0:(int)(factor*(mst+character.Level-1))+2*character.TpMaterials-n; current=android?0:(int)(factor*(mstWithGear+character.Level-1))+2*character.TpMaterials+ub[i]; }
                    // Attribute the indirect MST contribution to TP to its source, without changing the total.
                    if (key == "TP" && !android)
                    {
                        double factor = character.ClassName.StartsWith("FO") ? 1.5 : 1.0;
                        double mstWithMag = Math.Min(caps.GetProperty("MST").GetInt32(),mst+mag[2]);
                        int tpWithMaterials = (int)(factor*(mst+character.Level-1))+2*character.TpMaterials;
                        int tpWithMag = (int)(factor*(mstWithMag+character.Level-1))+2*character.TpMaterials;
                        int tpWithAllMst = (int)(factor*(mstWithGear+character.Level-1))+2*character.TpMaterials;
                        mag[i] = tpWithMag-tpWithMaterials;
                        ub[i] += tpWithAllMst-tpWithMag;
                    }
                    int? target = key switch
                    {
                        "HP" => vitalReferences.HP,
                        "TP" => vitalReferences.TP,
                        _ => hasHardCap ? caps.GetProperty(key).GetInt32() : null
                    };
                    string capText = target.HasValue ? target.Value.ToString() + (hasHardCap ? "" : "*") : "—";
                    string Signed(double value) => value.ToString("+0.#;-0.#;0");
                    Row(excess,hasHardCap,current,target,key,n.ToString(),Signed(bonuses[i]),Signed(mag[i]),Signed(ub[i]),((int)current).ToString(),capText);
                }
                general.Children.Add(grid);
                TextBlock Note(string key) => new() { Text = Loc.T(key), FontSize = 12, Foreground = Paint(174,199,221),
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,3,0,2) };
                general.Children.Add(Note("L074"));
                general.Children.Add(Note("Display.Scope"));
                general.Children.Add(Note("L076"));
                var notes = new StackPanel();
                notes.Children.Add(Note("Character.DashboardScope"));
                notes.Children.Add(Note("Character.MaxHpTpInfo"));
                general.Children.Add(new Expander { Header = Loc.T("Display.Limits"), Content = notes, Margin = new Thickness(0,5,0,0) });
            }
            redraw = Refresh;
            void Saved() { Refresh(); shell.RefreshCharacters(); }
            BuildMaterials(materials, materialActions, character, Saved, natural, caps);
            BuildGear(gear, gearActions, character, units, Saved);
            Refresh();
        }
        private static TextBlock Identity(Character character)
        {
            var identity = new TextBlock { FontSize = 14, Foreground = Paint(160,182,204), Margin = new Thickness(0,5,0,0) };
            identity.Inlines.Add(character.ClassName + "  ·  ");
            identity.Inlines.Add(new System.Windows.Documents.InlineUIContainer(new SectionIdIcon
            {
                SectionId = character.SectionId, Width = 19, Height = 19, Margin = new Thickness(0,0,5,0)
            }) { BaselineAlignment = BaselineAlignment.Center });
            identity.Inlines.Add(new System.Windows.Documents.Run(character.SectionId) { Foreground = SectionIdIcon.ColorFor(character.SectionId), FontWeight = FontWeights.SemiBold });
            identity.Inlines.Add("  ·  " + Loc.F("Character.LevelLabel", character.Level));
            return identity;
        }
        // WPF's TabControl copies the selected TabItem's content alignments onto
        // PART_SelectedContentHost. Set both explicitly, not just the template.
        private static TabItem SheetTab(string title, StackPanel body, StackPanel? actions = null) => new()
        {
            Header = title, Content = TabBody(body, actions),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };

        private static DockPanel TabBody(StackPanel body, StackPanel? actions = null)
        {
            var dock = new DockPanel { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            body.HorizontalAlignment = HorizontalAlignment.Stretch;
            if (actions != null)
            {
                var footer = new Border { Background = Paint(17,30,46), BorderBrush = Paint(43,65,86), BorderThickness = new Thickness(0,1,0,0), Padding = new Thickness(10,8,10,8), Child = actions };
                DockPanel.SetDock(footer, Dock.Bottom); dock.Children.Add(footer);
            }
            dock.Children.Add(new ScrollViewer { Content = body, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            return dock;
        }
        private static readonly SolidColorBrush Accent = Paint(99,216,240);
        private static SolidColorBrush Paint(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r,g,b));
        private static void StyleField(Control field) { field.Background=Paint(30,49,68); field.Foreground=Brushes.White; field.BorderBrush=Paint(61,88,112); field.Padding=new Thickness(8,6,8,6); if(field is TextBox t) { t.CaretBrush=Brushes.White; NumericInput.Attach(t); } }
        private static void StyleSave(Button button)
        {
            ActionIcon.Apply(button, "IconSave", "PioneerPrimary");
            button.Margin = new Thickness(8,0,0,0);
        }
        private static void StyleCombo(ComboBox box) { box.Background=Paint(16,30,46); box.Foreground=Brushes.White; box.BorderBrush=Paint(61,88,112); box.Padding=new Thickness(8,4,8,4); }
        private sealed class UnitOption {
            public string Id { get; } public string Name { get; } public int Stat { get; } public int Amount { get; }
            public UnitOption(string id,string name,int stat,int amount) { Id=id; Name=name; Stat=stat; Amount=amount; }
        }
        private void BuildGear(StackPanel panel, StackPanel actions, Character character, List<UnitOption> units, Action refresh) {
            TextBlock Text(string text, double size=14, Brush? color=null) => new TextBlock { Text=text, FontSize=size, Foreground=color ?? Brushes.White, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,2,0,2) };
            Border Card(UIElement child) => new Border { Child=child, Background=Paint(25,42,60), CornerRadius=new CornerRadius(8), Padding=new Thickness(8,6,8,6), Margin=new Thickness(0,0,0,6) };
            var overview=new StackPanel(); var info=Text("",16,Accent); overview.Children.Add(info);
            var progress=new ProgressBar { Minimum=0, Maximum=200, Height=9, Foreground=Accent, Background=Paint(48,65,84), Margin=new Thickness(0,8,0,4) }; overview.Children.Add(progress); panel.Children.Add(Card(overview));
            var split = new Grid { Margin = new Thickness(0,0,0,8) };
            split.ColumnDefinitions.Add(new ColumnDefinition());
            split.ColumnDefinitions.Add(new ColumnDefinition());
            var magPanel = new StackPanel { Margin = new Thickness(0,0,8,0) };
            var unitPanel = new StackPanel { Margin = new Thickness(8,0,0,0) };
            Grid.SetColumn(magPanel,0); Grid.SetColumn(unitPanel,1); split.Children.Add(magPanel); split.Children.Add(unitPanel);
            panel.Children.Add(split);
            magPanel.Children.Add(Text(Loc.T("L077"),19));
            var fields=new TextBox[4]; var hints=new TextBlock[4]; int[] initial={character.MagDef,character.MagPow,character.MagDex,character.MagMind};
            string[] names = GameConstants.StatKeys; string[] targets={"DFP","ATP","ATA","MST"}; double[] factors={1,2,0.5,2};
            bool android=new[]{"HUcast","HUcaseal","RAcast","RAcaseal"}.Contains(character.ClassName);
            var magGrid=new System.Windows.Controls.Primitives.UniformGrid { Columns=2 };
            for(int i=0;i<4;i++) {
                var content=new StackPanel(); content.Children.Add(Text(names[i],16));
                fields[i]=new TextBox { Text=initial[i].ToString(), MinHeight=30, MaxWidth=240, Margin=new Thickness(0,3,0,3) }; StyleField(fields[i]); fields[i].Padding=new Thickness(8,3,8,3); content.Children.Add(fields[i]);
                hints[i]=Text("",12,Accent); content.Children.Add(hints[i]);
                var card=Card(content); card.Margin=new Thickness(0,0,8,8); magGrid.Children.Add(card);
            }
            magPanel.Children.Add(magGrid);
            unitPanel.Children.Add(Text(Loc.T("L078"),19));
            unitPanel.Children.Add(Text(Loc.T("L079"),12,Paint(160,182,204)));
            var boxes=new ComboBox[4]; var unitHints=new TextBlock[4];
            var unitGrid=new System.Windows.Controls.Primitives.UniformGrid { Columns=2 };
            string UnitBonus(UnitOption? u) {
                if(u==null || u.Id=="") return Loc.T("L080");
                string[] stats={"ATP","MST","ATA","EVP","HP","TP","DFP","LCK"};
                if(u.Stat>=0 && u.Stat<8) return android && (u.Stat==1 || u.Stat==5) ? Loc.T("L081") : $"+{u.Amount} {stats[u.Stat]}";
                if(u.Stat==8) return Loc.F("L049", u.Amount, u.Amount/10.0);
                return Loc.T("L082");
            }
            for(int i=0;i<4;i++) {
                int slot=i; var content=new StackPanel(); content.Children.Add(Text(Loc.T("L083")+(i+1),15));
                boxes[i]=new ComboBox { ItemsSource=units, DisplayMemberPath="Name", SelectedValuePath="Id", IsTextSearchEnabled=true, Margin=new Thickness(0,3,0,3), MinHeight=32, MaxWidth=320, MaxDropDownHeight = 360 };
                StyleCombo(boxes[i]);
                boxes[i].SelectedValue=character.UnitIds != null && i<character.UnitIds.Length ? character.UnitIds[i] ?? "" : ""; if(boxes[i].SelectedIndex<0) boxes[i].SelectedIndex=0;
                content.Children.Add(boxes[i]); unitHints[i]=Text(UnitBonus(boxes[i].SelectedItem as UnitOption),12,Accent); content.Children.Add(unitHints[i]);
                boxes[i].SelectionChanged+=(_,_)=>unitHints[slot].Text=UnitBonus(boxes[slot].SelectedItem as UnitOption);
                var card=Card(content); card.Margin=new Thickness(0,0,8,8); unitGrid.Children.Add(card);
            }
            unitPanel.Children.Add(unitGrid);
            panel.Children.Add(Text(Loc.T("L084"),12,Paint(160,182,204)));
            var save=new Button { Content=Loc.T("L085"), Padding=new Thickness(12,7,12,7) }; StyleSave(save); actions.Children.Add(save);
            int[] v=new int[4];
            bool Validate() {
                bool valid=true; var parsed=new bool[4];
                for(int i=0;i<4;i++) { parsed[i]=int.TryParse(fields[i].Text,out v[i]) && v[i]>=0 && v[i]<=200; if(!parsed[i]) v[i]=0; valid &= parsed[i]; }
                int sum=v.Sum(); bool ok=valid && sum<=200 && (sum==0 || sum>=5);
                info.Text=!valid ? Loc.T("L086") : sum>200 ? Loc.F("L050", sum, sum-200) : sum>0 && sum<5 ? Loc.F("L051", sum) : Loc.F("L052", sum, 200-sum);
                info.Foreground=ok?Accent:Brushes.Salmon; progress.Foreground=info.Foreground; progress.Value=Math.Min(200,sum);
                for(int i=0;i<4;i++) { int max=Math.Max(0,200-sum+v[i]); bool fieldOk=parsed[i] && v[i]<=max; fields[i].BorderBrush=fieldOk?Paint(61,88,112):Brushes.Salmon; hints[i].Foreground=fieldOk?Accent:Brushes.Salmon; hints[i].Text=Loc.F("L053", (android && i==3?0:v[i]*factors[i]), targets[i], max); }
                return ok;
            }
            magFields = fields; unitBoxes = boxes;
            string[] ReadGear() => fields.Select(f => f.Text).Concat(boxes.Select(b => b.SelectedValue as string ?? "")).ToArray();
            var savedGear = ReadGear();
            gearChanged = () => !savedGear.SequenceEqual(ReadGear());
            foreach(var f in fields) f.TextChanged+=(_,_)=>save.IsEnabled=Validate(); save.IsEnabled=Validate();
            save.Click+=(_,_)=>{ if(!Validate()) return; try { var service=shell.Characters; var stored=service.LoadCharacters().Find(x=>x.Id==character.Id) ?? throw new InvalidOperationException(Loc.T("L087"));
                CharacterService.RequireSheetFields(character, stored, gear: true);
                var ids=boxes.Select(x=>x.SelectedValue as string ?? "").ToArray();
                stored.MagDef=v[0]; stored.MagPow=v[1]; stored.MagDex=v[2]; stored.MagMind=v[3]; stored.UnitIds=ids; service.UpdateCharacter(stored);
                character.MagDef=v[0]; character.MagPow=v[1]; character.MagDex=v[2]; character.MagMind=v[3]; character.UnitIds=ids; savedGear=ReadGear(); refresh(); MessageBox.Show(shell,Loc.T("L088"));
            } catch(Exception ex) { MessageBox.Show(shell,ex.Message); } };
        }
        private void BuildMaterials(StackPanel panel, StackPanel actions, Character character, Action refresh, JsonElement natural, JsonElement caps)
        {
            bool android = MaterialInference.IsAndroid(character.ClassName);
            int limit = MaterialInference.CommonLimit(character.ClassName);
            string[] names = { "Power (ATP)", "Mind (MST)", "Defense (DFP)", "Evade (EVP)", "Luck (LCK)", "HP", "TP" };
            int[] initial = MaterialInference.Read(character);
            var fields = new TextBox[7];
            var limits = new TextBlock[7];
            var before = MaterialDraft.Preview(character,natural,caps,initial);
            var previews = new TextBlock[7];
            var adds = new Button[7];
            var removes = new Button[7];
            var summary = new Grid { Margin = new Thickness(0,0,0,10) };
            panel.Children.Add(summary);
            Action<int?> Gauge(string caption,int maximum,Brush accent)
            {
                int column = summary.ColumnDefinitions.Count;
                summary.ColumnDefinitions.Add(new ColumnDefinition());
                var content = new StackPanel();
                var label = new TextBlock { Text=caption, Foreground=Paint(190,207,224), FontSize=13 };
                var total = new TextBlock { FontSize=16, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,2,0,6), TextWrapping=TextWrapping.Wrap };
                var bar = new ProgressBar { Maximum=maximum, Height=7, Background=Paint(48,65,84) };
                System.Windows.Automation.AutomationProperties.SetName(bar,caption);
                content.Children.Add(label); content.Children.Add(total); content.Children.Add(bar);
                var card = new Border { Background=Paint(28,48,67), CornerRadius=new CornerRadius(8),
                    Padding=new Thickness(12,8,12,10), Margin=new Thickness(0,0,6,0), Child=content };
                Grid.SetColumn(card,column); summary.Children.Add(card);
                return value =>
                {
                    bool ok = value.HasValue && value.Value <= maximum;
                    total.Foreground = bar.Foreground = ok ? accent : Brushes.Salmon;
                    bar.Value = Math.Min(maximum,value ?? 0);
                    bar.Visibility = value.HasValue ? Visibility.Visible : Visibility.Hidden;
                    total.Text = value is int n ? $"{n}/{maximum}  ·  " +
                        Loc.F(ok ? "L056" : "L057",Math.Abs(maximum-n)) : Loc.T("Sheet.Invalid");
                };
            }
            var common = Gauge(Loc.T("Character.CommonMaterials"),limit,Accent);
            var hp = Gauge("HP",125,Paint(101,224,177));
            var tp = android ? null : Gauge("TP",125,Paint(185,163,250));
            var status = new TextBlock { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,4,0,8), FontSize=13 };
            panel.Children.Add(status);
            var materialGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            panel.Children.Add(materialGrid);
            // Reflow existing controls rather than rebuilding the form and losing edits.
            panel.SizeChanged += (_, e) =>
            {
                int columns = e.NewSize.Width >= 1250 ? 3 : 2;
                if (materialGrid.Columns != columns) materialGrid.Columns = columns;
            };
            for (int i = 0; i < names.Length; i++)
            {
                var row = new DockPanel { Margin = new Thickness(0) };
                var field = new TextBox { Text=initial[i].ToString(), Width=64, IsEnabled=!(android && i is 1 or 6),
                    VerticalContentAlignment=VerticalAlignment.Center, TextAlignment=TextAlignment.Center, MinHeight=32, Margin=new Thickness(4,0,4,0) };
                StyleField(field); field.Padding=new Thickness(4,3,4,3); fields[i]=field;
                System.Windows.Automation.AutomationProperties.SetName(field,names[i]);
                var stepper = new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(8,0,0,0) };
                DockPanel.SetDock(stepper,Dock.Right);
                row.Children.Add(stepper);
                int index = i;
                Button Step(int delta)
                {
                    string caption = Loc.F(delta > 0 ? "Sheet.Add" : "Sheet.Subtract",names[index]);
                    var button = new Button { Content=delta > 0 ? "+" : "−", Width=32, MinHeight=32, FontSize=17,
                        Margin=new Thickness(0), Padding=new Thickness(0), ToolTip=caption };
                    System.Windows.Automation.AutomationProperties.SetName(button,caption);
                    button.Click += (_,_) =>
                    {
                        if (button.IsEnabled && int.TryParse(field.Text,out int n)) field.Text=(n+delta).ToString();
                    };
                    return button;
                }
                stepper.Children.Add(removes[i]=Step(-1));
                stepper.Children.Add(field);
                stepper.Children.Add(adds[i]=Step(1));
                var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(new TextBlock { Text = names[i], Foreground = Brushes.White });
                limits[i] = new TextBlock { Foreground = Accent, FontSize = 12, TextWrapping = TextWrapping.Wrap };
                previews[i] = new TextBlock { FontSize=13, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,2,0,0) };
                label.Children.Add(previews[i]);
                label.Children.Add(limits[i]);
                row.Children.Add(label);
                materialGrid.Children.Add(new Border { Child=row, Background=Paint(25,42,60), CornerRadius=new CornerRadius(8), Padding=new Thickness(10,5,10,5), Margin=new Thickness(0,0,6,6) });
            }
            var save = new Button { Content = Loc.T("L089"), Padding = new Thickness(12,7,12,7) };
            StyleSave(save); actions.Children.Add(save);
            int[] values = new int[7];
            materialFields = fields;
            string[] ReadMaterials() => fields.Select(f => f.Text).ToArray();
            var savedMaterials = ReadMaterials();
            materialsChanged = () => !savedMaterials.SequenceEqual(ReadMaterials());
            bool Validate()
            {
                var draft = new MaterialDraft(character.ClassName,ReadMaterials());
                values = draft.Values;
                common(draft.CommonUsed);
                hp(draft.Parsed[5] ? values[5] : null);
                tp?.Invoke(draft.Parsed[6] ? values[6] : null);
                var after = draft.IsValid ? MaterialDraft.Preview(character,natural,caps,values) : null;
                status.Foreground = !draft.IsValid ? Brushes.Salmon : materialsChanged() ? Paint(255,209,127) : Paint(190,207,224);
                status.Text = !draft.IsValid ? Loc.T("L102").Trim() :
                    Loc.T(materialsChanged() ? "Sheet.Draft" : "Sheet.Saved") + "  ·  " + Loc.F("Sheet.Scope",character.Level);
                for (int i=0;i<7;i++)
                {
                    bool enabled = fields[i].IsEnabled;
                    bool ok = draft.WithinLimit(i);
                    adds[i].IsEnabled = enabled && draft.CanAdd(i);
                    removes[i].IsEnabled = enabled && draft.CanSubtract(i);
                    limits[i].Text = !enabled ? Loc.T("L090") :
                        !ok ? Loc.F("Sheet.Range",draft.Maximum[i]) :
                        i < 5 && !draft.CommonUsed.HasValue ? "—" : Loc.F("Sheet.Room",draft.Maximum[i]-values[i]);
                    limits[i].Foreground = ok ? Paint(174,199,221) : Brushes.Salmon;
                    fields[i].BorderBrush = ok ? Paint(61,88,112) : Brushes.Salmon;
                    var line = previews[i];
                    line.Visibility = enabled && after != null ? Visibility.Visible : Visibility.Collapsed;
                    if (!enabled || after == null) continue;
                    var (effective,excess) = after[i];
                    int original = before[i].Effective;
                    line.Foreground = excess > 0 ? Paint(255,189,136) : effective != original ? Accent : Paint(190,207,224);
                    line.Text = MaterialInference.Keys[i] + " " + (original == effective ? $"{effective}" : $"{original} → {effective}");
                    if (excess > 0) line.Text += "  ·  " + Loc.F("Character.ExcessPoints",excess);
                }
                return draft.IsValid;
            }
            void Persist(int[] counts)
            {
                var service = shell.Characters;
                var stored = service.LoadCharacters().Find(c => c.Id == character.Id) ?? throw new InvalidOperationException(Loc.T("L087"));
                CharacterService.RequireSheetFields(character, stored, gear: false);
                MaterialInference.Apply(stored, counts);
                service.UpdateCharacter(stored);
                MaterialInference.Apply(character, counts);
                before = MaterialDraft.Preview(character,natural,caps,counts);
            }
            var infer = new Button { Content = Loc.T("L091"), Padding = new Thickness(12,6,12,6), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0) };
            panel.Children.Insert(1, infer);
            panel.Children.Insert(2, new TextBlock { Text = Loc.T("Character.ImportHint"), Foreground = Paint(160,182,204), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,4,0,7) });
            infer.Click += (_, _) =>
            {
                try
                {
                    var dialog = new Window { Title = Loc.T("L092"), Width = 800, Height = 540, MinWidth = 440, MinHeight = 380, Owner = shell, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Paint(11,18,32), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 14 };
                    var root = new DockPanel { Margin = new Thickness(16) }; dialog.Content = root;
                    var heading = new StackPanel { Margin = new Thickness(0,0,0,8) };
                    heading.Children.Add(new TextBlock { Text = Loc.T("L092"), Foreground = Accent, FontSize = 22, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                    heading.Children.Add(Identity(character));
                    DockPanel.SetDock(heading,Dock.Top); root.Children.Add(heading);
                    var footer = new StackPanel { Margin = new Thickness(0,8,0,0) };
                    var error = new TextBlock { Foreground = Brushes.Salmon, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,8), Visibility = Visibility.Collapsed };
                    footer.Children.Add(error);
                    var actionsRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                    var cancel = new Button { Content = Loc.T("L028"), IsCancel = true };
                    var calc = new Button { Content = Loc.T("Character.CalculateSave"), IsDefault = true }; StyleSave(calc);
                    actionsRow.Children.Add(cancel); actionsRow.Children.Add(calc); footer.Children.Add(actionsRow);
                    DockPanel.SetDock(footer,Dock.Bottom); root.Children.Add(footer);
                    var content = new StackPanel();
                    root.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                    content.Children.Add(new TextBlock { Text = Loc.T("Character.ImportInstructions"), Foreground = Paint(190,207,224), FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,8) });
                    var inputGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
                    content.Children.Add(inputGrid);
                    content.SizeChanged += (_, e) => {
                        int columns = e.NewSize.Width >= 580 ? 3 : 2;
                        if (inputGrid.Columns != columns) inputGrid.Columns = columns;
                    };
                    var inputs = new TextBox[7];
                    // Preserve valid unsaved edits as well as saved counts when reopening import.
                    var preferred = Validate() ? (int[])values.Clone() : MaterialInference.Read(character);
                    var suggested = MaterialInference.SuggestedStats(character,natural,caps,preferred);
                    for (int i=0;i<7;i++)
                    {
                        var card = new StackPanel();
                        card.Children.Add(new TextBlock { Text = MaterialInference.Keys[i], Foreground = Brushes.White, FontWeight = FontWeights.SemiBold });
                        inputs[i] = new TextBox { Text = suggested[i].ToString(), MinHeight = 30, Margin = new Thickness(0,3,0,2), IsEnabled = !(android && (i==1 || i==6)) };
                        StyleField(inputs[i]); inputs[i].Padding = new Thickness(8,3,8,3); card.Children.Add(inputs[i]);
                        card.Children.Add(new TextBlock { Text = Loc.F("Character.BaseStat", natural.GetProperty(MaterialInference.Keys[i]).GetInt32()), Foreground = Paint(160,182,204), FontSize = 12 });
                        inputGrid.Children.Add(new Border { Child = card, Background = Paint(25,42,60), CornerRadius = new CornerRadius(8), Padding = new Thickness(8,5,8,5), Margin = new Thickness(0,0,6,6) });
                    }
                    void ShowError(string message, int index = -1)
                    {
                        error.Text = message; error.Visibility = Visibility.Visible;
                        if(index>=0) { inputs[index].BorderBrush = Brushes.Salmon; inputs[index].BringIntoView(); inputs[index].Focus(); }
                    }
                    foreach (var input in inputs) input.TextChanged += (_,_) => { input.BorderBrush = Paint(61,88,112); error.Visibility = Visibility.Collapsed; };
                    calc.Click += (_,_) =>
                    {
                        var actual = new int[7];
                        for(int i=0;i<7;i++) if(!int.TryParse(inputs[i].Text,out actual[i])) { ShowError(Loc.T("L095"),i); return; }
                        if(!MaterialInference.TryInfer(character.ClassName,character.Level,natural,caps,actual,out var counts,out var reason,out int index,preferred))
                        {
                            string message;
                            if (reason == "L097" && index >= 0 && !(android && (index==1 || index==6)))
                            {
                                long reference = index == 6
                                    ? (long)((character.ClassName.StartsWith("FO", StringComparison.Ordinal) ? 1.5 : 1.0) * (Math.Min(actual[1],caps.GetProperty("MST").GetInt32()) + (long)character.Level - 1))
                                    : natural.GetProperty(MaterialInference.Keys[index]).GetInt32();
                                long delta = actual[index] - reference;
                                message = delta < 0
                                    ? Loc.F("Character.ImportRuleBelowBase", MaterialInference.Keys[index], actual[index], reference)
                                    : Loc.F("Character.ImportRuleEven", MaterialInference.Keys[index], reference);
                            }
                            else
                            {
                                message = Loc.T(reason);
                            }
                            ShowError(message,index); return;
                        }
                        try { Persist(counts); }
                        catch(Exception ex) { ShowError(Loc.T("L100")+ex.Message); return; }
                        for(int i=0;i<7;i++) fields[i].Text = counts[i].ToString();
                        savedMaterials = ReadMaterials(); save.IsEnabled = Validate(); refresh(); dialog.DialogResult = true;
                    };
                    dialog.ShowDialog();
                }
                catch(Exception ex) { MessageBox.Show(shell, Loc.T("L100")+ex.Message); }
            };
            foreach (var field in fields) field.TextChanged += (_, _) => save.IsEnabled = Validate();
            save.IsEnabled = Validate();
            save.Click += (_, _) =>
            {
                if (!Validate()) return;
                try
                {
                    Persist(values);
                    savedMaterials = ReadMaterials();
                    save.IsEnabled = Validate();
                    refresh();
                    MessageBox.Show(shell, Loc.T("L099"));
                }
                catch (Exception ex) { MessageBox.Show(shell, Loc.T("L100") + ex.Message); }
            };
        }
    }
}
