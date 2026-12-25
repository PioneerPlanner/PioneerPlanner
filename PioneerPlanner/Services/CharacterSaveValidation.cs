using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Validate before deserialization can synthesize a missing GUID or before a write.
internal static class CharacterSaveValidation
{
    internal const int MaxBytes = 32 * 1024 * 1024;
    private static InvalidDataException Invalid(string field) => new(Loc.F("Save.InvalidRoster", field));

    internal static List<Character> Parse(string? json)
    {
        if (json == null) return new(); // Only an absent file means no roster.
        try
        {
            if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes) throw Invalid("characters.json");
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            if (doc.RootElement.ValueKind != JsonValueKind.Array) throw Invalid("characters.json");
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("Id", out var id) ||
                    id.ValueKind != JsonValueKind.String || !id.TryGetGuid(out var guid) || guid == Guid.Empty)
                    throw Invalid("Id");
                // Duplicate JSON properties can otherwise silently override values.
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in e.EnumerateObject()) if (!names.Add(p.Name)) throw Invalid(p.Name);
            }
            var chars = JsonSerializer.Deserialize<List<Character>>(json) ?? throw Invalid("characters.json");
            Validate(chars);
            return chars;
        }
        catch (JsonException ex) { throw new InvalidDataException(Loc.F("Save.InvalidRoster", ex.Path ?? "characters.json"), ex); }
    }

    internal static void Validate(IEnumerable<Character> chars)
    {
        var ids = new HashSet<Guid>();
        foreach (var c in chars)
        {
            if (c == null || c.Id == Guid.Empty || !ids.Add(c.Id)) throw Invalid("Id");
            if (c.Name == null) throw Invalid("Name");
            if (!GameConstants.Classes.Contains(c.ClassName)) throw Invalid("ClassName");
            if (!GameConstants.Sections.Contains(c.SectionId)) throw Invalid("SectionId");
            if (c.Level is < 1 or > 200) throw Invalid("Level");
            if (c.Experience < 0 || c.Meseta < 0) throw Invalid("Experience / Meseta");
            var materials = MaterialInference.Read(c);
            // Structural upper bounds; class-specific incompatibilities are handled by the next lot.
            if (materials.Any(v => v < 0) || materials.Take(5).Sum(v => (long)v) > 250 ||
                materials[5] > 125 || materials[6] > 125) throw Invalid("Materials");
            var mag = new[] { c.MagDef, c.MagPow, c.MagDex, c.MagMind };
            if (mag.Any(v => v < 0) || mag.Sum(v => (long)v) > 200) throw Invalid("MAG");
            // Legacy short or null arrays already mean empty slots in the views.
            if (c.UnitIds is { Length: > 4 }) throw Invalid("UnitIds");
        }
    }
}
