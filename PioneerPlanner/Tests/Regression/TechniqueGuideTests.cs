using System.IO;
using PioneerPlanner.Services;
internal static partial class Program
{
    private static void TechniqueGuideTests(string data)
    {
        var items=EncyclopediaCatalog.Load(Path.Combine(data,"items_catalog.json"));
        var shop=ShopCatalog.Load(data,id=>items.Find(id)?.Parameters);
        var guide=new TechniqueGuide(items,shop);
        Run("Techniques: GC weapon and shield links, damage, piercing and range",()=>{
            Check(guide.Gear(0).Any(x=>x.Item.Id=="000A04" && x.Percent==40 && !x.Range),"Laconium");
            Check(guide.Gear(0).Any(x=>x.Item.Id=="01023E" && x.Percent==30),"Foie Merge");
            Check(guide.Gear(18).Any(x=>x.Item.Id=="005700" && x.Pierce),"Demonic Fork");
            Check(guide.Gear(15).Any(x=>x.Range && x.Item.Id=="01023A"),"Resta Merge");
            Check(TechniqueGuide.Resistance(18)=="EDK" && TechniqueGuide.Resistance(15)=="","Support resistance");
            foreach(var t in TechniqueCatalog.Definitions)
            {
                Check(TechniqueGuide.ClassBonus(t.Id,true).Length>0 && TechniqueGuide.ClassBonus(t.Id,false).Length>0,"Class");
                foreach(var b in guide.Gear(t.Id)) Check(items.Find(b.Item.Id)==b.Item && !b.Item.Placeholder,"Broken link");
            }
        });
        Run("Techniques: shop coverage and prices for every disk and character level",()=>{
            Check(guide.ShopKnown && guide.Price("030200",5)==500,"Foie price");
            for(int player=1;player<=200;player++)
            {
                var offers=shop.Query(ShopKind.Disk,player,0,0);
                foreach(var t in TechniqueCatalog.Definitions)
                {
                    var offer=offers.SingleOrDefault(x=>x.Id==t.DiskId);
                    for(int level=1;level<=t.MaxDiskLevel;level++)
                    {
                        var ranges=guide.Bands(t.DiskId,level);
                        bool included=ranges!=null && ranges.Split(", ").Any(r=>{
                            var pair=r.Split('–');return player>=int.Parse(pair[0]) && player<=int.Parse(pair[^1]);});
                        Check(included==(offer?.DiskLevels?.Includes(level)==true),"Shop band");
                        if(included && offer?.Price is ShopRange p)
                            Check(guide.Price(t.DiskId,level) is int price && p.Includes(price),"Shop price");
                    }
                }
            }
        });
    }
}
