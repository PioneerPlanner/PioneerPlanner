using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services;

// Local display preferences only. Not part of game data or character backups.
internal sealed class EncyclopediaLayoutPreferences(string root)
{
    private string PathFor(bool enemy) => Path.Combine(root, "Layout", enemy ? "enemies-columns-v1.json" : "items-columns-v1.json");

    internal bool Reset() => InterfacePreferencesReset.DeleteFile(PathFor(false)) &
        InterfacePreferencesReset.DeleteFile(PathFor(true));

    internal static double[]? Normalize(double[]? weights)
    {
        if (weights is not { Length: 3 } || weights.Any(v => !double.IsFinite(v) || v <= 0)) return null;
        // Scale first to avoid overflow on malformed or unusually large inputs.
        var maximum = weights.Max();
        var scaled = weights.Select(v => v / maximum).ToArray();
        var total = scaled.Sum();
        var normalized = scaled.Select(v => v / total).ToArray();
        return normalized.All(v => v >= 0.000001) ? normalized : null;
    }

    internal double[]? Load(bool enemy)
    {
        try
        {
            var path = PathFor(enemy);
            using var stream = File.OpenRead(path);
            if (stream.Length > 4096) return null;
            return Normalize(JsonSerializer.Deserialize<double[]>(stream));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException)
        {
            return null;
        }
    }

    internal bool Save(bool enemy, double[]? weights)
    {
        var normalized = Normalize(weights);
        if (normalized == null) return false;
        var path = PathFor(enemy);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp, JsonSerializer.Serialize(normalized));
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
