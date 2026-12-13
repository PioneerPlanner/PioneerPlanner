using System;
using System.IO;
using System.Text.Json;

namespace PioneerPlanner.Services;

// Coordinates are in the same native desktop units as the monitor work area.
internal sealed record SavedWindowPlacement(int X, int Y, int Width, int Height, bool Maximized)
{
    internal bool IsValid => X is >= -1000000 and <= 1000000 && Y is >= -1000000 and <= 1000000 &&
        Width is >= 100 and <= 100000 && Height is >= 100 and <= 100000;

    internal SavedWindowPlacement Fit(int left, int top, int right, int bottom)
    {
        if (right <= left || bottom <= top) return this;
        int width = Math.Min(Width, right - left);
        int height = Math.Min(Height, bottom - top);
        return this with
        {
            X = Math.Clamp(X, left, right - width),
            Y = Math.Clamp(Y, top, bottom - height),
            Width = width,
            Height = height
        };
    }
}

// Separate from game data, character backups and encyclopedia column preferences.
internal sealed class WindowPlacementPreferences(string root)
{
    private string FilePath => Path.Combine(root, "Layout", "main-window-v1.json");

    internal bool Reset() => InterfacePreferencesReset.DeleteFile(FilePath);

    internal SavedWindowPlacement? Load()
    {
        try
        {
            using var stream = File.OpenRead(FilePath);
            if (stream.Length > 4096) return null;
            var value = JsonSerializer.Deserialize<SavedWindowPlacement>(stream);
            return value?.IsValid == true ? value : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException)
        {
            return null;
        }
    }

    internal bool Save(SavedWindowPlacement? value)
    {
        if (value?.IsValid != true) return false;
        string path = FilePath;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp, JsonSerializer.Serialize(value));
            File.Move(temp, path, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
    }
}
