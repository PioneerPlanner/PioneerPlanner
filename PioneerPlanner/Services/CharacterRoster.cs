using System;
using System.Collections.Generic;
using System.Linq;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Presentation-only filtering; the saved roster and its order remain untouched.
internal static class CharacterRoster
{
    internal static List<Character> Filter(IEnumerable<Character> characters, string? search, string? className, int sort)
    {
        string query = (search ?? "").Trim();
        bool Matches(string? text) => (text ?? "").Contains(query, StringComparison.OrdinalIgnoreCase);
        var filtered = characters.Where(c => (string.IsNullOrEmpty(className) || string.Equals(c.ClassName, className, StringComparison.Ordinal))
            && (Matches(c.Name) || Matches(c.ClassName) || Matches(c.SectionId)));
        return (sort switch
        {
            1 => filtered.OrderByDescending(c => c.Level).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase),
            2 => filtered.OrderBy(c => c.Level).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase),
            3 => filtered.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => filtered.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
        }).ToList();
    }
}
