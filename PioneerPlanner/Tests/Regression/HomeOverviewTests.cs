using System.IO;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;

internal static partial class Program
{
    private static void HomeOverviewTests(string data)
    {
        Run("Home: last sheet follows identity, newest fallback, reset and damaged preference", () =>
        {
            InTemporaryRoster(root =>
            {
                var store = new DisplayPreferences(root);
                var older = new Character { Name="Same", CreatedAt=new DateTime(2020,1,1) };
                var newer = new Character { Name="Same", CreatedAt=new DateTime(2022,1,1) };
                Character[] roster = [older,newer];
                Check(LastSheetPreference.Resolve([],null) == null && store.LoadLastSheet() == null, "No character fabricated");
                Check(LastSheetPreference.Resolve(roster,null) == newer, "Newest fallback");
                Check(store.SaveSize(InterfaceSize.Comfort) && store.SaveLastSheet(older.Id), "Write last character");
                older.Name = "Renamed";
                Check(LastSheetPreference.Resolve(roster,new DisplayPreferences(root).LoadLastSheet()) == older &&
                    LastSheetPreference.Resolve([newer],older.Id) == newer, "Broken identity after rename or deletion");
                Check(!store.SaveLastSheet(Guid.Empty) && store.LoadLastSheet() == older.Id, "Invalid identity replaced valid one");
                string path=Path.Combine(root,"Layout","last-sheet-display-v1.json");
                Check(!File.ReadAllText(path).Contains(older.Name), "Preference contains name");
                File.WriteAllText(path,"{");
                Check(store.LoadLastSheet()==null && store.LoadSize()==InterfaceSize.Comfort, "Malformed selection affected other settings");
                Check(store.SaveLastSheet(newer.Id) && store.Reset() && !File.Exists(path), "Last sheet survived reset");
                Check(!File.Exists(Path.Combine(root,"characters.json")), "Selection created roster");
            });
        });
        Run("Home: same global collection and pending items as the farming view in both languages", () =>
        {
            var items = EncyclopediaCatalog.Load(Path.Combine(data,"items_catalog.json"));
            var table = new DropTableCatalog(items, EnemyCatalog.Load(Path.Combine(data,"enemies.json")));
            var marks = new FarmCollection();
            var initial = HomeFarmSummary.Read(table,marks,true)!;
            Check(initial.Collection == new CollectionProgress(0,332) && initial.Preview.Count == 0 &&
                  initial.Goals.Total == 0, "Empty collection");
            var ids = table.Rows.Select(row => row.Item.Id).Distinct().Take(6).ToArray();
            foreach (string id in ids) marks.SetPriority(id,true);
            marks.SetOwned(ids[0],true);
            marks.SetPriority("00FFFF",true);
            marks.SetOwned("00FFFF",true);
            foreach (bool french in new[] {true,false})
            {
                var actual = HomeFarmSummary.Read(table,marks,french)!;
                Check(actual.Collection == new CollectionProgress(1,332) && actual.Goals == new CollectionProgress(1,6),
                    "Duplicate references or unknown items counted");
                var expected = FarmObjectiveCatalog.Objectives(table,marks,french,false).Take(3)
                    .Select(row => new HomeObjective(row.Item.Id, table.DisplayItemName(row,french)));
                Check(actual.Preview.Count == 3 && actual.Preview.SequenceEqual(expected), "Wrong pending identity or localized order");
            }
            foreach (string id in ids) marks.SetOwned(id,true);
            var done = HomeFarmSummary.Read(table,marks,true)!;
            Check(done.Preview.Count==0 && done.Goals==new CollectionProgress(6,6), "Completed goals still pending");
            InTemporaryRoster(root =>
            {
                Directory.CreateDirectory(Path.Combine(root,"Saves"));
                string path=FarmCollection.SavePath(root);
                File.WriteAllText(path,"broken");
                Check(HomeFarmSummary.Read(table,new FarmCollection(root),false)==null &&
                    File.ReadAllText(path)=="broken", "Unreadable collection displayed as empty or overwritten");
            });
        });
        Run("Home: French and English labels, live summaries and navigation captions", () =>
        {
            foreach (string suffix in new[] { "Goals","Roster","Level200","Targets","Loading","Recent","Newest","Resume","OpenSheet",
                "Welcome","NoRoster","CollectionTitle","Shared","Percent","Owned","NoCollection","NoGoals","StarHint",
                "GoalsDone","OpenGoals","Planner","Running","PlanHint","Route","BuildResult","Stale" })
            foreach (bool french in new[] {true,false})
            {
                var key="Home."+suffix;
                var text=Loc.T(key,french);
                Check(!string.IsNullOrWhiteSpace(text) && text!=key, "Missing caption "+key);
                _=string.Format(text,1,2,3,4);
            }
        });
    }
}
