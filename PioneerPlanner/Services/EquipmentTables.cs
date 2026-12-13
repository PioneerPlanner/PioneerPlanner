using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace PioneerPlanner.Services;

// Optional, read-only companion tables. Keep just the relevant arrays and class
// limits, never a second copy of Items or any player data.
internal sealed class EquipmentTables
{
    private int? _starBase, _specialBase;
    private JsonElement _stars, _specials, _boosts, _techBoosts, _combinations;
    private readonly Dictionary<string, JsonElement> _texts = new();
    private readonly Dictionary<string, JsonElement> _limits = new();

    internal static JsonElement Field(JsonElement obj, string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var v) ? v : default;
    internal static JsonElement At(JsonElement a, int? index) =>
        a.ValueKind == JsonValueKind.Array && index is int i && i >= 0 && i < a.GetArrayLength() ? a[i] : default;
    private static int? Int(JsonElement v) =>
        v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
    internal static int? Number(JsonElement obj, string key, int max = 65535)
    {
        var n = Int(Field(obj, key));
        return n is >= 0 && n <= max ? n : null;
    }
    private static string? Text(JsonElement v) =>
        v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) && v.GetString() != "????"
            ? v.GetString() : null;
    private static JsonElement Copy(JsonElement v) => v.ValueKind == JsonValueKind.Undefined ? default : v.Clone();

    internal static EquipmentTables Load(string folder)
    {
        var result = new EquipmentTables();
        void Read(string name, Action<JsonElement> consume)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, name)));
                consume(doc.RootElement);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // An unavailable companion file leaves its fields unknown, never zero.
            }
        }
        Read("items.json", root =>
        {
            result._starBase = Number(root, "StarValueBaseIndex");
            result._specialBase = Number(root, "SpecialStarsBaseIndex");
            result._stars = Copy(Field(root, "StarValues"));
            result._specials = Copy(Field(root, "Specials"));
            result._boosts = Copy(Field(root, "StatBoosts"));
            result._techBoosts = Copy(Field(root, "TechBoosts"));
            result._combinations = Copy(Field(root, "ItemCombinations"));
        });
        foreach (var lang in new[] { "fr", "en" })
            Read("text_" + lang + ".json", root =>
            {
                var collections = Field(root, "collections");
                result._texts[lang] = Copy(At(collections, 0));
                result._texts[lang + "Tech"] = Copy(At(collections, 4));
            });
        Read("characters.json", root =>
        {
            var classes = Field(root, "classes");
            if (classes.ValueKind != JsonValueKind.Array) return;
            foreach (var c in classes.EnumerateArray())
                if (Text(Field(c, "class")) is string name)
                    result._limits[name] = Copy(Field(c, "maxStatsDisplay"));
        });
        return result;
    }

    internal int? Stars(int textId)
    {
        var value = Int(At(_stars, textId - _starBase));
        return value is >= 0 and <= 12 ? value : null;
    }
    // Only the exact, unrestricted-by-extra-fields Merge recipes are used here.
    // Other combinations can have wildcard codes or additional requirements.
    internal (string Base, string Material)? MergeRecipe(string id)
    {
        if (_combinations.ValueKind != JsonValueKind.Array) return null;
        (string Base, string Material)? result = null;
        foreach (var row in _combinations.EnumerateArray())
        {
            if (Number(row, "ResultItem", 0xFFFFFF) is not int packed ||
                !EncyclopediaItemId.TryFromPackedCode(packed, out var output) || output != id) continue;
            if (Number(row, "CharClass", 255) != 255 || Number(row, "Grind", 255) != 255 ||
                Number(row, "Level", 255) != 255 || Number(row, "MagLevel", 255) != 255 ||
                Number(row, "EquippedItem", 0xFFFFFF) is not int equipped ||
                Number(row, "UsedItem", 0xFFFFFF) is not int used ||
                !EncyclopediaItemId.TryFromPackedCode(equipped, out var basis) ||
                !EncyclopediaItemId.TryFromPackedCode(used, out var material) ||
                !basis.StartsWith("0102", StringComparison.Ordinal) || !material.StartsWith("030E", StringComparison.Ordinal) ||
                result.HasValue) return null;
            result = (basis, material);
        }
        return result;
    }
    // Exact non-MAG recipes only. 255 denotes no additional encoded requirement;
    // ordinary equipment requirements still apply. Unsupported restrictions are not guessed.
    internal sealed record MaterialRecipe(string Base, string Result, int? Level, int? Grind);
    internal IReadOnlyList<MaterialRecipe> MaterialRecipes(string materialId)
    {
        var result = new List<MaterialRecipe>();
        if (_combinations.ValueKind != JsonValueKind.Array) return result;
        foreach (var row in _combinations.EnumerateArray())
        {
            if (Number(row, "UsedItem", 0xFFFFFF) is not int used ||
                !EncyclopediaItemId.TryFromPackedCode(used, out var material) || material != materialId ||
                Number(row, "EquippedItem", 0xFFFFFF) is not int equipped ||
                Number(row, "ResultItem", 0xFFFFFF) is not int packed ||
                !EncyclopediaItemId.TryFromPackedCode(equipped, out var basis) ||
                !EncyclopediaItemId.TryFromPackedCode(packed, out var output) ||
                !(basis.StartsWith("00", StringComparison.Ordinal) || basis.StartsWith("0101", StringComparison.Ordinal) || basis.StartsWith("0102", StringComparison.Ordinal)) ||
                !(output.StartsWith("00", StringComparison.Ordinal) || output.StartsWith("0101", StringComparison.Ordinal) || output.StartsWith("0102", StringComparison.Ordinal)) ||
                Number(row, "CharClass", 255) != 255 || Number(row, "MagLevel", 255) != 255 ||
                Number(row, "Level", 255) is not int level || (level > 200 && level != 255) ||
                Number(row, "Grind", 255) is not int grind) continue;
            var recipe = new MaterialRecipe(basis, output, level == 255 ? null : level, grind == 255 ? null : grind);
            if (!result.Contains(recipe)) result.Add(recipe);
        }
        return result.AsReadOnly();
    }
    internal JsonElement Boost(int? index) => At(_boosts, index);
    internal JsonElement TechBoost(int? index) => At(_techBoosts, index);
    internal int? Limit(string name, string stat) => Number(_limits.GetValueOrDefault(name), stat);
    internal string? Technique(int id, bool fr) => Text(At(_texts.GetValueOrDefault(fr ? "frTech" : "enTech"), id));
    internal string? Special(int id, bool fr)
    {
        if (id is < 1 or > 40 || At(_specials, id).ValueKind != JsonValueKind.Object || _specialBase != 459) return null;
        return Text(At(_texts.GetValueOrDefault(fr ? "fr" : "en"), _specialBase + id));
    }
}

// The GC eligibility byte encodes three independent groups. A class must match
// its profession, species AND sex. Use class names, never JSON row positions.
internal static class EquipmentClasses
{
    internal static bool? Allowed(int? flags, string name)
    {
        int required = name switch
        {
            "HUmar" => 0x49, "HUnewearl" => 0xA1, "HUcast" => 0x51, "HUcaseal" => 0x91,
            "RAmar" => 0x4A, "RAmarl" => 0x8A, "RAcast" => 0x52, "RAcaseal" => 0x92,
            "FOmar" => 0x4C, "FOmarl" => 0x8C, "FOnewm" => 0x64, "FOnewearl" => 0xA4,
            _ => 0
        };
        return flags is >= 0 and <= 255 && required != 0 ? (flags.Value & required) == required : null;
    }
}
