using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services;

// Catalog identifiers are not display names or the text IDs in item parameters.
// Preserve the existing four-digit MAG keys and six-digit keys for other items.
internal static class EncyclopediaItemId
{
    internal static bool TryNormalize(string? value, out string id)
    {
        id = string.Empty;
        if (value is null) return false;
        var key = value.Trim().ToUpperInvariant();
        if (key.Length != 4 && key.Length != 6) return false;
        foreach (char c in key)
            if (!(c >= '0' && c <= '9') && !(c >= 'A' && c <= 'F')) return false;
        if (key.StartsWith("02", StringComparison.Ordinal))
        {
            // A packed MAG reference can only be shortened if its final byte is zero.
            if (key.Length == 6 && !key.EndsWith("00", StringComparison.Ordinal)) return false;
            id = key[..4];
            return true;
        }
        if (key.Length != 6 || !(key.StartsWith("00", StringComparison.Ordinal) ||
            key.StartsWith("0101", StringComparison.Ordinal) || key.StartsWith("0102", StringComparison.Ordinal) ||
            key.StartsWith("0103", StringComparison.Ordinal) || key.StartsWith("03", StringComparison.Ordinal))) return false;
        id = key;
        return true;
    }

    internal static bool TryFromPackedCode(int packed, out string id)
    {
        id = string.Empty;
        return packed >= 0 && packed <= 0xFFFFFF && TryNormalize(packed.ToString("X6", CultureInfo.InvariantCulture), out id);
    }

    internal static string Category(string id) => id[..2] switch
    {
        "00" => "weapon", "02" => "mag", "03" => "tool",
        "01" when id.StartsWith("0101", StringComparison.Ordinal) => "armor",
        "01" when id.StartsWith("0102", StringComparison.Ordinal) => "shield",
        "01" when id.StartsWith("0103", StringComparison.Ordinal) => "unit",
        _ => throw new InvalidDataException("Unknown item category.")
    };
}

// Raw parameters remain available, but are not interpreted as verified game statistics.
// Parameters is a cloned JSON value: it remains valid after the input document is disposed.
internal sealed record EncyclopediaItem(string Id, string Category, int TextId,
    string EnglishName, string FrenchName, bool Placeholder, JsonElement Parameters,
    string? EnglishDescription = null, string? FrenchDescription = null)
{
    internal string Name(bool french) => french ? FrenchName : EnglishName;
    internal string? Description(bool french) => french ? FrenchDescription : EnglishDescription;
}

internal sealed class EncyclopediaCatalog
{
    private readonly Dictionary<string, EncyclopediaItem> _byId;
    private readonly IReadOnlyList<EncyclopediaItem> _all;

    private EncyclopediaCatalog(Dictionary<string, EncyclopediaItem> items)
    {
        _byId = items;
        _all = Array.AsReadOnly(items.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray());
    }

    internal IReadOnlyList<EncyclopediaItem> All => _all;
    internal DropReferences Drops { get; private set; } = DropReferences.Empty;
    internal EquipmentTables Equipment { get; private set; } = new();

    internal static EncyclopediaCatalog Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var catalog = Parse(document.RootElement);
        catalog.Equipment = EquipmentTables.Load(Path.GetDirectoryName(Path.GetFullPath(path))!);
        catalog.Drops = DropReferences.Load(Path.GetDirectoryName(Path.GetFullPath(path))!, catalog);
        return catalog;
    }

    internal static EncyclopediaCatalog Parse(JsonElement root)
    {
        if (root.GetProperty("schema_version").GetInt32() != 1)
            throw new InvalidDataException("Unsupported item catalog schema.");
        var items = new Dictionary<string, EncyclopediaItem>(StringComparer.Ordinal);
        foreach (var property in root.GetProperty("items").EnumerateObject())
        {
            if (!EncyclopediaItemId.TryNormalize(property.Name, out var id))
                throw new InvalidDataException("Invalid item catalog key: " + property.Name);
            var value = property.Value;
            var category = value.GetProperty("category").GetString();
            if (category != EncyclopediaItemId.Category(id))
                throw new InvalidDataException("Item category mismatch: " + id);
            var names = value.GetProperty("name");
            var english = names.GetProperty("en").GetString();
            var french = names.GetProperty("fr").GetString();
            var parameters = value.GetProperty("parameters");
            if (string.IsNullOrWhiteSpace(english) || string.IsNullOrWhiteSpace(french) || parameters.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Incomplete item entry: " + id);
            var entry = new EncyclopediaItem(id, category!, value.GetProperty("text_id").GetInt32(),
                english, french, value.GetProperty("placeholder_name").GetBoolean(), parameters.Clone(),
                ReadDescription(value, "en"), ReadDescription(value, "fr"));
            if (!items.TryAdd(id, entry)) throw new InvalidDataException("Duplicate item identifier: " + id);
        }
        return new EncyclopediaCatalog(items);
    }

    // Descriptions are optional catalog text. Never guess values for game format fields.
    private static string? ReadDescription(JsonElement item, string language)
    {
        if (!item.TryGetProperty("description", out var descriptions) || descriptions.ValueKind != JsonValueKind.Object ||
            !descriptions.TryGetProperty(language, out var value) || value.ValueKind != JsonValueKind.String) return null;
        var text = string.Join(" ", value.GetString()!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length == 0 || text.All(c => c == '?') || text.Replace("%%", "").Contains('%')) return null;
        return text.Replace("%%", "%");
    }

    internal EncyclopediaItem? Find(string? code) => EncyclopediaItemId.TryNormalize(code, out var id) &&
        _byId.TryGetValue(id, out var item) ? item : null;

    internal EncyclopediaItem? FindPacked(int packed) => EncyclopediaItemId.TryFromPackedCode(packed, out var id) &&
        _byId.TryGetValue(id, out var item) ? item : null;

    // Query in either language, without merging entries with identical names.
    // The default hides catalog placeholders; the caller can opt in for diagnostics.
    internal IReadOnlyList<EncyclopediaItem> Search(string? query = null, string? category = null,
        bool french = false, bool includePlaceholders = false)
    {
        var text = query?.Trim() ?? string.Empty;
        var compare = CultureInfo.GetCultureInfo(french ? "fr-FR" : "en-US").CompareInfo;
        const CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        var exact = EncyclopediaItemId.TryNormalize(text, out var normalized);
        return Array.AsReadOnly(_all.Where(item => (includePlaceholders || !item.Placeholder) &&
            (string.IsNullOrEmpty(category) || string.Equals(category, item.Category, StringComparison.OrdinalIgnoreCase)) &&
            (text.Length == 0 || (exact && item.Id == normalized) ||
                item.Id.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                compare.IndexOf(item.EnglishName, text, options) >= 0 || compare.IndexOf(item.FrenchName, text, options) >= 0))
            .OrderBy(item => item.Name(french).Trim(), StringComparer.Create(CultureInfo.GetCultureInfo(french ? "fr-FR" : "en-US"), true))
            .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray());
    }
}
