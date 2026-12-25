using System.Collections.Generic;
using System.Linq;

namespace PioneerPlanner.Services;

internal sealed class TechniqueGuide
{
    internal sealed record Boost(EncyclopediaItem Item, int Percent, bool Range, bool Pierce);
    private readonly Dictionary<int,List<Boost>> _gear = new();
    private readonly Dictionary<(string,int),List<ShopRange>> _bands = new();
    private readonly Dictionary<(string,int),int> _prices = new();
    internal bool ShopKnown { get; }

    private readonly EquipmentTables _equipment;
    internal bool Compatible(EncyclopediaItem item,string cls) => item.Category switch
    {
        "weapon"=>new WeaponData(item,_equipment).CanEquip(cls)==true,
        "shield"=>new ShieldData(item,_equipment).CanEquip(cls)==true,
        _=>false
    };

    internal TechniqueGuide(EncyclopediaCatalog items, ShopCatalog shops)
    {
        _equipment=items.Equipment;
        void Add(int id, Boost boost)
        {
            if (!_gear.TryGetValue(id,out var list)) _gear[id] = list = new();
            list.Add(boost);
        }
        foreach (var item in items.All.Where(x=>!x.Placeholder))
        {
            if (item.Category == "weapon")
            {
                var w = new WeaponData(item,items.Equipment);
                if (w.Visible)
                    foreach (var b in w.Techniques) Add(b.Tech,new(item,b.Percent,b.Range,b.Pierce));
            }
            else if (item.Category is "armor" or "shield")
                foreach (var b in new DefensiveEffects(item,items.Equipment).Techniques)
                    Add(b.Tech,new(item,b.Percent,b.Range,false));
        }
        ShopKnown = shops.HasData(ShopKind.Disk,0,0);
        if (!ShopKnown) return;
        for (int player=1;player<=200;player++)
        foreach (var offer in shops.Query(ShopKind.Disk,player,0,0))
        {
            if (offer.DiskLevels is not ShopRange disk) continue;
            for (int level=disk.Low;level<=disk.High;level++)
            {
                var key = (offer.Id,level);
                if (!_bands.TryGetValue(key,out var ranges)) _bands[key] = ranges = new();
                if (ranges.Count>0 && ranges[^1].High == player-1)
                    ranges[^1] = new(ranges[^1].Low,player);
                else ranges.Add(new(player,player));
                if (offer.Price is ShopRange price && disk.Low>0)
                    _prices[key] = price.Low / disk.Low * level;
            }
        }
    }
    internal IEnumerable<Boost> Gear(int id) => _gear.TryGetValue(id,out var values) ? values : [];
    internal string? Bands(string id,int level) => _bands.TryGetValue((id,level),out var values) ? string.Join(", ",values) : null;
    internal int? Price(string id,int level) => _prices.TryGetValue((id,level),out var value) ? value : null;
    internal static string Resistance(int id) => id switch
    {
        >=0 and <=2 => "EFR", >=3 and <=5 => "EIC", >=6 and <=8 => "ETH",
        9 => "ELT", 18 => "EDK", _ => ""
    };
    internal static string ClassBonus(int id, bool fr)
    {
        string damage = fr ? "dégâts" : "damage", range = fr ? "portée" : "range";
        return id switch
        {
            0 or 3 or 6 => $"FOnewearl  ·  +30 % {damage}",
            1 or 4 or 7 => $"FOmar, FOnewm  ·  +30 % {damage}",
            2 or 5 or 8 => $"FOnewm  ·  +30 % {damage}",
            9 => $"FOmar  ·  +30 % {damage}\nFOmarl  ·  +50 % {damage}",
            10 or 13 => $"FOmar, FOmarl  ·  {range} ×2",
            15 or 16 => $"FOmarl, FOnewearl  ·  {range} ×2",
            18 => fr ? "FOnewearl  ·  Megid traverse les cibles" : "FOnewearl  ·  Megid pierces targets",
            _ => fr ? "Aucun bonus de classe répertorié." : "No class bonus listed."
        };
    }
}
