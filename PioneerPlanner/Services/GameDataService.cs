using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services
{
    public class GameDataService
    {
        private readonly string _dataFolder = Path.Combine(AppContext.BaseDirectory, "Data");

        public JsonDocument Load(string fileName)
        {
            string path = Path.Combine(_dataFolder, fileName);
            return JsonDocument.Parse(File.ReadAllText(path));
        }

        internal EncyclopediaCatalog LoadItemCatalog() =>
            EncyclopediaCatalog.Load(Path.Combine(_dataFolder, "items_catalog.json"));

        public int CountItems()
        {
            using var document = Load("items_catalog.json");
            return document.RootElement.GetProperty("items").EnumerateObject().Count();
        }

        public int CountEnemies()
        {
            using var document = Load("enemies.json");
            return document.RootElement.GetProperty("enemyDefinitions").GetArrayLength();
        }
    }
}
