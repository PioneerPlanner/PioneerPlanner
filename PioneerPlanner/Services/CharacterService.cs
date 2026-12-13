using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

public class CharacterService
{
    private readonly string _saveFolder;
    private readonly string _saveFile;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private sealed record Revision(string? Json);
    // Attach immutable read versions to the actual objects handed to callers.
    // Weak keys avoid retaining discarded lists and views.
    private readonly ConditionalWeakTable<List<Character>, Revision> _lists = new();
    private readonly ConditionalWeakTable<Character, Revision> _characters = new();

    public CharacterService() : this(Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "PioneerPlanner", "Saves")) { }

    internal CharacterService(string folder)
    {
        _saveFolder = Path.GetFullPath(folder);
        Directory.CreateDirectory(_saveFolder);
        _saveFile = Path.Combine(_saveFolder, "characters.json");
    }

    private static List<Character> Parse(string? json) => CharacterSaveValidation.Parse(json);

    private void Track(Character character, Revision revision)
    {
        _characters.Remove(character);
        _characters.Add(character, revision);
    }

    private void Track(List<Character> characters, Revision revision)
    {
        _lists.Remove(characters);
        _lists.Add(characters, revision);
        foreach (var character in characters) Track(character, revision);
    }

    public List<Character> LoadCharacters()
    {
        using var guard = ProfileWriteLock.Acquire(_saveFolder);
        var revision = new Revision(ProfileWriteLock.ReadRevision(_saveFile));
        var characters = Parse(revision.Json);
        Track(characters, revision);
        return characters;
    }

    private static Revision Expected<T>(ConditionalWeakTable<T, Revision> table, T key) where T : class =>
        table.TryGetValue(key, out var revision) ? revision :
            throw new InvalidOperationException(Loc.T("Save.Conflict"));

    private Revision Commit(List<Character> characters)
    {
        CharacterSaveValidation.Validate(characters);
        string json = JsonSerializer.Serialize(characters, Options);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > CharacterSaveValidation.MaxBytes)
            throw new InvalidDataException(Loc.F("Save.InvalidRoster", "characters.json"));
        ProfileWriteLock.AtomicWrite(_saveFile, json);
        return new Revision(json);
    }

    public void SaveCharacters(List<Character> characters)
    {
        using var guard = ProfileWriteLock.Acquire(_saveFolder);
        string? actual = ProfileWriteLock.ReadRevision(_saveFile);
        ProfileWriteLock.RequireRevision(Expected(_lists, characters).Json, actual);
        var previous = Parse(actual).ToDictionary(c => c.Id);
        foreach (var candidate in characters)
            if (candidate != null && previous.TryGetValue(candidate.Id, out var before))
                CharacterIdentityValidation.RequireChange(before, candidate);
        Track(characters, Commit(characters));
    }

    public void AddCharacter(Character character)
    {
        using var guard = ProfileWriteLock.Acquire(_saveFolder);
        var characters = Parse(ProfileWriteLock.ReadRevision(_saveFile));
        if (characters.Any(c => c.Id == character.Id))
            throw new InvalidOperationException(Loc.T("Save.Conflict"));
        characters.Add(character);
        Track(character, Commit(characters));
    }

    public void DeleteCharacter(Character expected)
    {
        using var guard = ProfileWriteLock.Acquire(_saveFolder);
        string? actual = ProfileWriteLock.ReadRevision(_saveFile);
        ProfileWriteLock.RequireRevision(Expected(_characters, expected).Json, actual);
        var characters = Parse(actual);
        if (characters.Count(c => c.Id == expected.Id) != 1)
            throw new InvalidOperationException(Loc.T("Save.Conflict"));
        characters.RemoveAll(c => c.Id == expected.Id);
        Commit(characters);
        _characters.Remove(expected);
    }

    public void UpdateCharacter(Character character) => UpdateCharacter(character, character);

    // Modal identity editor returns a clone; its revision must come from the original.
    public void UpdateCharacter(Character expected, Character replacement)
    {
        using var guard = ProfileWriteLock.Acquire(_saveFolder);
        string? actual = ProfileWriteLock.ReadRevision(_saveFile);
        ProfileWriteLock.RequireRevision(Expected(_characters, expected).Json, actual);
        var characters = Parse(actual);
        if (expected.Id != replacement.Id || characters.Count(c => c.Id == expected.Id) != 1)
            throw new InvalidOperationException(Loc.T("Save.Conflict"));
        int index = characters.FindIndex(c => c.Id == expected.Id);
        CharacterIdentityValidation.RequireChange(characters[index], replacement);
        characters[index] = replacement;
        var revision = Commit(characters);
        if (!ReferenceEquals(expected, replacement)) _characters.Remove(expected);
        Track(replacement, revision);
    }

    // A cached sheet can keep independent drafts. Refuse changes to its own
    // fields or identity, but preserve newer changes to unrelated field groups.
    internal static void RequireSheetFields(Character expected, Character current, bool gear)
    {
        bool identity = expected.Id == current.Id && expected.Name == current.Name &&
            expected.ClassName == current.ClassName && expected.SectionId == current.SectionId &&
            expected.Level == current.Level && expected.IsOnline == current.IsOnline;
        bool same = gear ? expected.MagDef == current.MagDef && expected.MagPow == current.MagPow &&
            expected.MagDex == current.MagDex && expected.MagMind == current.MagMind &&
            (expected.UnitIds ?? []).SequenceEqual(current.UnitIds ?? []) :
            MaterialInference.Read(expected).SequenceEqual(MaterialInference.Read(current));
        if (!identity || !same) throw new InvalidOperationException(Loc.T("Save.Conflict"));
    }
}
