using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services;

// Only the app-managed files are included. User-selected MAG/build exports are separate.
internal static class LocalBackupService
{
    internal const int Version = 2;
    private const long MaxBytes = 32 * 1024 * 1024;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    internal sealed record Snapshot(int SchemaVersion, string CharactersJson, string Language, string? CollectionJson = null);
    internal static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PioneerPlanner");
    private static string CharactersPath(string root) => Path.Combine(root, "Saves", "characters.json");
    private static string LanguagePath(string root) => Path.Combine(root, "language.txt");

    internal static Snapshot Capture(string root, string language)
    {
        using var guard = ProfileWriteLock.Acquire(Path.Combine(root, "Saves"));
        using var collectionGuard = ProfileWriteLock.Acquire(Path.Combine(root, "Saves"), "collection.write.lock");
        return CaptureLocked(root, language);
    }

    private static Snapshot CaptureLocked(string root, string language)
    {
        var path = CharactersPath(root);
        // The preferred language may be different from the disk preference, but
        // an invalid existing file must not disappear into a normal recovery archive.
        var languagePath = LanguagePath(root);
        if (File.Exists(languagePath) && ReadLimited(languagePath).Trim() is not ("fr" or "en"))
            throw new InvalidDataException(Loc.T("Backup.InvalidText"));
        var snapshot = new Snapshot(Version, File.Exists(path) ? ReadLimited(path) : "[]", language,
            FarmCollection.Read(FarmCollection.SavePath(root)) ?? FarmCollection.EmptyJson);
        Validate(snapshot);
        return snapshot;
    }

    internal static int Validate(Snapshot? snapshot)
    {
        if (snapshot == null || snapshot.SchemaVersion is not (1 or Version) || snapshot.CharactersJson == null ||
            snapshot.Language is not ("fr" or "en"))
            throw new InvalidDataException("Invalid or unsupported PioneerPlanner backup.");
        if ((snapshot.SchemaVersion == 1 && snapshot.CollectionJson != null) ||
            (snapshot.SchemaVersion == Version && snapshot.CollectionJson == null))
            throw new InvalidDataException("Invalid backup collection version.");
        if (snapshot.CollectionJson != null) FarmCollection.ValidateBackup(snapshot.CollectionJson);
        return CharacterSaveValidation.Parse(snapshot.CharactersJson).Count;
    }

    internal static Snapshot Read(string path)
    {
        var json = ReadLimited(path);
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException(Loc.T("Backup.InvalidText"));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in document.RootElement.EnumerateObject())
            if (!seen.Add(property.Name)) throw new InvalidDataException(Loc.T("Backup.DuplicateField"));
        var snapshot = JsonSerializer.Deserialize<Snapshot>(json);
        Validate(snapshot);
        // Existing V1/V2 files have no checksum. Reject an invalid present
        // checksum before the restore confirmation or any local write.
        if (document.RootElement.TryGetProperty("ContentSha256", out var digest) &&
            (digest.ValueKind != JsonValueKind.String ||
             !string.Equals(digest.GetString(), ContentHash(snapshot!), StringComparison.Ordinal)))
            throw new InvalidDataException(Loc.T("Backup.Integrity"));
        return snapshot!;
    }

    internal static void Write(string path, Snapshot snapshot) => WriteSnapshot(path, snapshot, external: true);

    private static void WriteSnapshot(string path, Snapshot snapshot, bool external)
    {
        var json = SerializeLimited(snapshot);
        if (external) SafeUserExport.Write(path, json);
        else AtomicWrite(path, json);
    }

    // Checks accidental changes only. BinaryWriter uses a little-endian Int32
    // and length-prefixed UTF-8 strings so the digest is independent of the
    // outer JSON formatting, culture, property order and escaping.
    private static string ContentHash(Snapshot snapshot)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, new System.Text.UTF8Encoding(false, true), leaveOpen: true);
        writer.Write(snapshot.SchemaVersion);
        writer.Write(snapshot.CharactersJson);
        writer.Write(snapshot.Language);
        writer.Write(snapshot.CollectionJson != null);
        if (snapshot.CollectionJson is { } collection) writer.Write(collection);
        writer.Flush();
        return Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length))));
    }

    private static string SerializeLimited(Snapshot snapshot)
    {
        Validate(snapshot);
        var json = JsonSerializer.Serialize(new
        {
            snapshot.SchemaVersion, snapshot.CharactersJson, snapshot.Language, snapshot.CollectionJson,
            ContentSha256 = ContentHash(snapshot)
        }, Options);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes)
            throw new InvalidDataException("Backup exceeds the supported size.");
        return json;
    }

    // Replace only managed files. Make a recovery archive before changing any of them.
    // If a write fails, attempt to restore the previous file contents and report recovery path.
    internal static string Restore(string root, Snapshot snapshot, string currentLanguage,
        Func<string, bool>? confirmCorrupt = null)
    {
        Validate(snapshot);
        using var guard = ProfileWriteLock.Acquire(Path.Combine(root, "Saves"));
        using var collectionGuard = ProfileWriteLock.Acquire(Path.Combine(root, "Saves"), "collection.write.lock");
        var chars = CharactersPath(root);
        var lang = LanguagePath(root);
        var collection = FarmCollection.SavePath(root);
        // A valid normal recovery stays a .ppbackup. For a damaged or oversized
        // current profile, save exact raw bytes by streaming, not into memory.
        string stamp = $"before-restore-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
        string recovery = Path.Combine(root, "Recovery", stamp + ".ppbackup");
        var paths = new[] { chars, lang, collection };
        var previousBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var rawCopies = new Dictionary<string, string>(StringComparer.Ordinal);
        string? previousJson = null;
        try
        {
            previousJson = SerializeLimited(CaptureLocked(root, currentLanguage));
            foreach (var path in paths)
                if (File.Exists(path)) previousBytes[path] = ReadBytesLimited(path,
                    path == collection ? FarmCollection.MaxBytes : MaxBytes);
        }
        catch (InvalidDataException) { previousJson = null; }
        catch (JsonException) { previousJson = null; }
        if (previousJson != null) AtomicWrite(recovery, previousJson);
        else
        {
            previousBytes.Clear();
            recovery = Path.Combine(root, "Recovery", stamp + "-quarantine");
            if (confirmCorrupt == null || !confirmCorrupt(recovery))
                throw new OperationCanceledException();
            // Fail closed on any copy error. Never touch the managed files until
            // ALL required originals have been copied, flushed and verified.
            if (Directory.Exists(recovery) || File.Exists(recovery)) throw new IOException("Recovery destination already exists.");
            Directory.CreateDirectory(recovery);
            foreach (var path in paths)
            {
                if (!File.Exists(path)) continue;
                string copy = Path.Combine(recovery, Path.GetFileName(path));
                CopyVerified(path, copy, overwrite: false);
                rawCopies.Add(path, copy);
            }
        }

        void Rollback(string path)
        {
            if (rawCopies.TryGetValue(path, out var copy)) CopyVerified(copy, path, overwrite: true);
            else if (previousBytes.TryGetValue(path, out var bytes)) WriteBytes(path, bytes);
            else File.Delete(path);
        }
        bool wroteChars = false, wroteLang = false, wroteCollection = false;
        try
        {
            ProfileWriteLock.AtomicWrite(chars, snapshot.CharactersJson); wroteChars = true;
            // Legacy backups have no collection: leave its bytes untouched.
            if (snapshot.CollectionJson != null)
            {
                ProfileWriteLock.AtomicWrite(collection, snapshot.CollectionJson); wroteCollection = true;
            }
            ProfileWriteLock.AtomicWrite(lang, snapshot.Language); wroteLang = true;
        }
        catch (Exception ex)
        {
            var rollbackErrors = new List<Exception>();
            if (wroteCollection) try { Rollback(collection); } catch (Exception e) { rollbackErrors.Add(e); }
            if (wroteChars) try { Rollback(chars); } catch (Exception e) { rollbackErrors.Add(e); }
            if (wroteLang) try { Rollback(lang); } catch (Exception e) { rollbackErrors.Add(e); }
            throw new IOException($"Restore failed. Recovery: {recovery}. Rollback errors: {rollbackErrors.Count}.", ex);
        }
        return recovery;
    }

    private static byte[] ReadBytesLimited(string path, long limit = MaxBytes)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > limit) throw new InvalidDataException("File exceeds the supported size.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new InvalidDataException("File changed during recovery.");
        return bytes;
    }

    private static void WriteBytes(string path, byte[] bytes)
    {
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes); stream.Flush(flushToDisk: true); }
            File.Move(temp, full, overwrite: true);
        }
        finally { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    // Stream to a neighbouring temporary file, verify the bytes before committing,
    // and use the same path for rollback of arbitrarily large originals.
    private static void CopyVerified(string source, string destination, bool overwrite)
    {
        string full = Path.GetFullPath(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(flushToDisk: true);
            }
            input.Position = 0;
            var expected = SHA256.HashData(input);
            using (var verify = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read))
                if (verify.Length != input.Length || !expected.SequenceEqual(SHA256.HashData(verify)))
                    throw new IOException("Recovery verification failed.");
            File.Move(temp, full, overwrite);
        }
        finally { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    private static string ReadLimited(string path) =>
        StrictSaveText.Read(path, MaxBytes, Loc.T("Backup.InvalidText"));
    private static void AtomicWrite(string path, string content) => ProfileWriteLock.AtomicWrite(path, content);
}
