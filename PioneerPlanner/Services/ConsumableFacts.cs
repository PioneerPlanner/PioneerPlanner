using System;
using System.Collections.Generic;
using System.Globalization;

namespace PioneerPlanner.Services;

internal sealed partial class EncyclopediaBrowser
{
    // Explicit canonical identities: an unknown code is not assigned the effect of
    // another item merely because it shares a family prefix or translated name.
    private void AddConsumableFacts(List<ItemFact> facts, EncyclopediaItem item)
    {
        void Add(string key, string value, string? color = null) => facts.Add(new(T(key), value, color));
        void Effect(string key) => Add("Consumable.Effect", T("Consumable.Effect." + key));
        void Note(string key) => Add("Weapon.Notes", T("Consumable.Note." + key));
        var culture = CultureInfo.GetCultureInfo(_french ? "fr-FR" : "en-US");
        string? materialStat = item.Id switch
        {
            "030B00" => "ATP", "030B01" => "MST", "030B02" => "EVP", "030B03" => "HP",
            "030B04" => "TP", "030B05" => "DFP", "030B06" => "LCK", _ => null
        };
        if (materialStat != null)
        {
            Add("Consumable.Effect", materialStat + " +2", "Positive");
            Note("Permanent");
            if (materialStat is "HP" or "TP")
                Add("Consumable.Budget", T("Consumable.VitalBudget"));
            else
                Add("Consumable.Budget", string.Format(culture, T("Consumable.CommonBudget"),
                    MaterialInference.CommonLimit("HUmar"), MaterialInference.CommonLimit("HUnewearl")));
            if (materialStat is "MST" or "TP") Note("NoAndroid");
            if (materialStat == "TP") Note("TpAccess");
        }
        else if (item.Id.StartsWith("0302", StringComparison.Ordinal) &&
                 int.TryParse(item.Id[4..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int tech) &&
                 tech is >= 0 and <= 18 && EquipmentTables.Number(item.Parameters, "Tech", 18) == tech)
        {
            Effect("Disk");
            Note("DiskLevel");
            Note("NoAndroid");
        }
        else
        {
            switch (item.Id)
            {
                case "030000": case "030001": Effect("HpPartial"); Note("Recovery"); break;
                case "030002": Effect("HpFull"); break;
                case "030100": case "030101": Effect("TpPartial"); Note("Recovery"); Note("NoAndroid"); break;
                case "030102": Effect("TpFull"); Note("NoAndroid"); break;
                case "030300": Effect("Sol"); break;
                case "030400": Effect("Moon"); break;
                case "030500": Effect("Star"); break;
                case "030600": Effect("Antidote"); break;
                case "030601": Effect("Antiparalysis"); break;
                case "030700": Effect("Telepipe"); break;
                case "030800": Effect("TrapVision"); break;
                case "030900": Effect("Scape"); break;
                case "030A00": case "030A01": case "030A02":
                    int expected = item.Id[5] - '0' + 1;
                    if (EquipmentTables.Number(item.Parameters, "Amount", 3) == expected)
                        Add("Consumable.Effect", string.Format(culture, T("Consumable.Effect.Grinder"), expected), "Positive");
                    Note("GrindCap");
                    break;
                case "030F00": Effect("AddSlot"); break;
            }
        }
        int food = Array.IndexOf(GameConstants.FoodIds, item.Id);
        if (food >= 0)
        {
            Add("Consumable.MagFood", T("Consumable.MagFoodValue"));
            int referencePrice = GameConstants.FoodPrices[food];
            // Do not infer price/stock for other objects from their raw Cost field.
            if (EquipmentTables.Number(item.Parameters, "Cost") == referencePrice)
                Add("Consumable.FoodPrice", referencePrice.ToString("N0", culture) + " Meseta");
        }
    }
}
