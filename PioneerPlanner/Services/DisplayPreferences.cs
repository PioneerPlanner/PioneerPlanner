using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PioneerPlanner.Services;

internal sealed record ItemDisplaySettings(int Version, ItemSection Section, WeaponSort WeaponOrder,
    DefenseSort ArmorOrder, DefenseSort ShieldOrder, UnitSort UnitOrder,
    bool WeaponPanel, bool ArmorPanel, bool ShieldPanel, bool UnitPanel)
{
    internal bool IsValid => Version == 1 && Enum.IsDefined(Section) && Enum.IsDefined(WeaponOrder) &&
        Enum.IsDefined(ArmorOrder) && Enum.IsDefined(ShieldOrder) && Enum.IsDefined(UnitOrder);
}

internal sealed record EnemyDisplaySettings(int Version, int Episode, string Difficulty, string Mode)
{
    internal bool IsValid => Version == 1 && (Episode is 1 or 2) &&
        EnemyCatalog.Difficulties.Contains(Difficulty) && EnemyCatalog.Modes.Contains(Mode);
}

internal sealed record MagDisplaySettings(int Version, int Grouping)
{
    internal bool IsValid => Version == 1 && Grouping is >= 0 and <= 2;
}

internal enum InterfaceSize { Compact, Standard, Comfort }

internal sealed record ShellDisplaySettings(int Version, InterfaceSize? Size)
{
    internal bool IsValid => Version == 1 && Size is { } size && Enum.IsDefined(size);

    // Keep at least the existing tool design area (220 sidebar + 1000 workspace).
    // Finite sizes are in WPF logical units, already adjusted for Windows scaling.
    // WPF already reports dimensions in device-independent units.
    internal static double FitScale(InterfaceSize size, double width, double height)
    {
        double preferred = Factor(size, width, height);
        if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0)
            return preferred;
        // Allow for the title bar and frame below the former minimum size.
        double available = Math.Min((width - 16) / 934, (height - 40) / 560);
        return Math.Min(preferred, Math.Max(0.65, available));
    }

    internal static (double Width, double Height) InitialSize(double width, double height)
        => (Math.Clamp(width, 740, 1280), Math.Clamp(height, 410, 800));

    internal static double Factor(InterfaceSize size, double width, double height) => size switch
    {
        InterfaceSize.Compact => 0.94,
        InterfaceSize.Comfort when double.IsFinite(width) && double.IsFinite(height) =>
            Math.Clamp(Math.Min(width / 1220, height / 680), 1, 1.12),
        _ => 1
    };
}

// Only presentation settings, never searches, character data or calculator drafts.
// Independent files allow a broken or unused view to leave the others untouched.
internal sealed class DisplayPreferences(string root)
{
    private string PathFor(string name) => Path.Combine(root, "Layout", name + "-display-v1.json");
    internal bool Reset() => InterfacePreferencesReset.DeleteFile(PathFor("items")) &
        InterfacePreferencesReset.DeleteFile(PathFor("enemies")) &
        InterfacePreferencesReset.DeleteFile(PathFor("mags")) &
        InterfacePreferencesReset.DeleteFile(PathFor("shell")) &
        InterfacePreferencesReset.DeleteFile(PathFor("last-sheet"));

    internal Guid? LoadLastSheet() => Load<LastSheetPreference>("last-sheet", x => x.IsValid)?.Id;
    internal bool SaveLastSheet(Guid id) => Save("last-sheet", new LastSheetPreference(1, id), x => x.IsValid);

    internal InterfaceSize LoadSize() => Load<ShellDisplaySettings>("shell", x => x.IsValid)?.Size ?? InterfaceSize.Standard;
    internal bool SaveSize(InterfaceSize value) => Save("shell", new ShellDisplaySettings(1, value), x => x.IsValid);

    internal ItemDisplaySettings? LoadItems() => Load<ItemDisplaySettings>("items", x => x.IsValid);
    internal EnemyDisplaySettings? LoadEnemies() => Load<EnemyDisplaySettings>("enemies", x => x.IsValid);
    internal MagDisplaySettings? LoadMags() => Load<MagDisplaySettings>("mags", x => x.IsValid);
    internal bool SaveItems(ItemDisplaySettings? value) => Save("items", value, x => x.IsValid);
    internal bool SaveEnemies(EnemyDisplaySettings? value) => Save("enemies", value, x => x.IsValid);
    internal bool SaveMags(MagDisplaySettings? value) => Save("mags", value, x => x.IsValid);

    private T? Load<T>(string name, Func<T, bool> valid) where T : class
    {
        try
        {
            using var stream = File.OpenRead(PathFor(name));
            if (stream.Length > 4096) return null;
            var value = JsonSerializer.Deserialize<T>(stream);
            return value != null && valid(value) ? value : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException)
        { return null; }
    }

    private bool Save<T>(string name, T? value, Func<T, bool> valid) where T : class
    {
        if (value == null || !valid(value)) return false;
        string path = PathFor(name), temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp, JsonSerializer.Serialize(value));
            File.Move(temp, path, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { return false; }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
    }
}
