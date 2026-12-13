using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Localization;

namespace PioneerPlanner.Services;

// One global set of canonical item IDs, independent of characters and drop sources.
// A failed read or write must never silently replace the player's collection.
internal sealed class FarmCollection
{
    private const int Version = 2;
    internal const int MaxBytes = 1024 * 1024;
    private readonly string? _path;
    private string? _revision;
    private HashSet<string> _owned = new(StringComparer.Ordinal);
    private HashSet<string> _priorities = new(StringComparer.Ordinal);
    internal string? LoadError { get; }
    internal event Action<string>? Changed;
    internal int Count => _owned.Count;
    internal FarmCollection(string? root = null)
    {
        if (root == null) return; // Isolated, in-memory workspace for regression tests.
        _path = SavePath(root);
        try
        {
            _revision = Read(_path);
            (_owned, _priorities) = Parse(_revision);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or System.Security.SecurityException)
        {
            LoadError = ex.GetBaseException().Message;
        }
    }
    internal bool IsOwned(string id) => EncyclopediaItemId.TryNormalize(id, out var key) && _owned.Contains(key);
    internal bool IsPriority(string id) => EncyclopediaItemId.TryNormalize(id, out var key) && _priorities.Contains(key);
    internal void SetOwned(string id, bool owned) => SetMark(id, owned, priority: false);
    internal void SetPriority(string id, bool priority) => SetMark(id, priority, priority: true);
    private void SetMark(string id, bool value, bool priority)
    {
        if (LoadError != null) throw new InvalidOperationException(Loc.T("Farm.CollectionUnavailable"));
        if (!EncyclopediaItemId.TryNormalize(id, out var key)) throw new InvalidDataException(Loc.T("Farm.CollectionInvalid"));
        var current = priority ? _priorities : _owned;
        if (current.Contains(key) == value) return;
        var next = new HashSet<string>(current, StringComparer.Ordinal);
        if (value) next.Add(key); else next.Remove(key);
        var owned = priority ? _owned : next;
        var priorities = priority ? next : _priorities;
        if (_path != null)
        {
            using var guard = ProfileWriteLock.Acquire(Path.GetDirectoryName(_path)!, "collection.write.lock");
            ProfileWriteLock.RequireRevision(_revision, Read(_path));
            var options = new JsonSerializerOptions { WriteIndented = true };
            var ownedIds = owned.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            // Preserve the v1 representation whenever there are no objectives.
            // The same atomic write and revision cover both kinds of marks.
            var json = priorities.Count == 0
                ? JsonSerializer.Serialize(new { Version = 1, Owned = ownedIds }, options)
                : JsonSerializer.Serialize(new { Version, Owned = ownedIds, Priorities = priorities.OrderBy(x => x, StringComparer.Ordinal).ToArray() }, options);
            if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes) throw new InvalidDataException(Loc.T("Farm.CollectionInvalid"));
            ProfileWriteLock.AtomicWrite(_path, json);
            _revision = json;
        }
        _owned = owned;
        _priorities = priorities;
        Changed?.Invoke(key);
    }
    internal static string SavePath(string root) => Path.Combine(root, "Saves", "collection-v1.json");
    internal const string EmptyJson = "{\"Version\":1,\"Owned\":[]}";
    internal static (int Owned, int Priorities) ValidateBackup(string json)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes)
            throw new InvalidDataException(Loc.T("Farm.CollectionInvalid"));
        var (owned, priorities) = Parse(json);
        return (owned.Count, priorities.Count);
    }

    // A code can be syntactically valid but outside the current farm corpus.
    // Report that difference without discarding either kind of stored mark.
    internal static (int Owned, int Priorities) CountOutsideCatalog(string json, DropReferences drops)
    {
        ValidateBackup(json);
        var (owned, priorities) = Parse(json);
        return (owned.Count(id => drops.ForItem(id).Count == 0),
            priorities.Count(id => drops.ForItem(id).Count == 0));
    }

    internal static string? Read(string path)
    {
        try
        {
            return StrictSaveText.Read(path, MaxBytes, Loc.T("Farm.CollectionInvalid"));
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }
    private static (HashSet<string> Owned, HashSet<string> Priorities) Parse(string? json)
    {
        var owned = new HashSet<string>(StringComparer.Ordinal);
        var priorities = new HashSet<string>(StringComparer.Ordinal);
        if (json == null) return (owned, priorities);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("Version", out var version) || version.ValueKind != JsonValueKind.Number ||
            !version.TryGetInt32(out int v) || (v != 1 && v != Version) ||
            root.EnumerateObject().Count() != (v == 1 ? 2 : 3) || !root.TryGetProperty("Owned", out var entries))
            throw new InvalidDataException(Loc.T("Farm.CollectionInvalid"));
        ReadIds(entries, owned);
        if (v == Version)
        {
            if (!root.TryGetProperty("Priorities", out var targets)) throw new InvalidDataException(Loc.T("Farm.CollectionInvalid"));
            ReadIds(targets, priorities);
        }
        return (owned, priorities);
    }
    private static void ReadIds(JsonElement entries, HashSet<string> result)
    {
        if (entries.ValueKind != JsonValueKind.Array) throw new InvalidDataException(Loc.T("Farm.CollectionInvalid"));
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || !EncyclopediaItemId.TryNormalize(entry.GetString(), out var key) || !result.Add(key))
                throw new InvalidDataException(Loc.T("Farm.CollectionInvalid"));
        }
    }
}
