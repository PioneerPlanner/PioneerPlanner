using System;
using System.IO;
using PioneerPlanner.Localization;

namespace PioneerPlanner.Services;

// Persistent empty lock files: ownership is the open handle, not file existence.
// Never delete a lock file, as another process may already have opened it.
internal static class ProfileWriteLock
{
    internal static FileStream Acquire(string folder, string name = "characters.write.lock")
    {
        var full = Path.GetFullPath(folder);
        Directory.CreateDirectory(full);
        try
        {
            return new FileStream(Path.Combine(full, name), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new IOException(Loc.T(name == "instance.lock" ? "Save.InstanceBusy" : "Save.WriteBusy"), ex);
        }
    }

    internal static string? ReadRevision(string path)
    {
        try
        {
            return StrictSaveText.Read(path, CharacterSaveValidation.MaxBytes,
                Loc.F("Save.InvalidRoster", "characters.json"));
        }
        catch (FileNotFoundException) { return null; }
    }

    internal static void RequireRevision(string? expected, string? actual)
    {
        if (!string.Equals(expected, actual, StringComparison.Ordinal))
            throw new InvalidOperationException(Loc.T("Save.Conflict"));
    }

    internal static void AtomicWrite(string path, string content, System.Text.Encoding? encoding = null)
    {
        string full = Path.GetFullPath(path);
        string temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        try
        {
            // CreateNew avoids overwriting an unrelated temporary file. Flush before commit.
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = new StreamWriter(stream, encoding ?? new System.Text.UTF8Encoding(false), 4096, leaveOpen: true))
                    writer.Write(content);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, full, overwrite: true);
        }
        finally
        {
            try { File.Delete(temp); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
