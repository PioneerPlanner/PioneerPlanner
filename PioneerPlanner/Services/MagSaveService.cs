using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PioneerPlanner.Models;
using PioneerPlanner.Localization;
using static PioneerPlanner.Services.GameConstants;

namespace PioneerPlanner.Services;

/// <summary>JSON persistence and validation, independent of WPF dialogs.</summary>
internal static class MagSaveService
{
    internal const long MaxBytes = 32L * 1024 * 1024;
    private static readonly JsonSerializerOptions SaveOptions = new()
    {
        IncludeFields = true,
        AllowDuplicateProperties = false,
        WriteIndented = true
    };

    internal static void Write(string path, SavedMag save)
    {
        var json = JsonSerializer.Serialize(save, SaveOptions);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes)
            throw new InvalidDataException(Loc.T("Mag.SaveTooLarge"));
        SafeUserExport.Write(path, json);
    }

    internal static SavedMag Read(string path, JsonElement catalog, string invalidMessage)
    {
        var save = JsonSerializer.Deserialize<SavedMag>(StrictSaveText.Read(path, MaxBytes, invalidMessage), SaveOptions);
        if (save == null || save.Version != 1 || !ValidState(save.State, catalog) ||
            save.Undo == null || save.History == null || save.Undo.Length != save.History.Length ||
            !save.Undo.All(s => ValidState(s, catalog)) || save.History.Any(x => x == null) ||
            save.ClassIndex < 0 || save.ClassIndex >= Classes.Length ||
            save.SectionIndex < 0 || save.SectionIndex >= Sections.Length)
            throw new InvalidDataException(invalidMessage);
        return save;
    }

    private static bool ValidState(MagSimulator? s, JsonElement catalog) =>
        s != null && s.Form is >= 0 and <= LastRareForm && s.Stats != null && s.Stats.Length == 4 &&
        s.Stats.All(x => x >= 0 && x <= MaxMagLevel * StatScale + StatScale - 1) &&
        s.Level >= InitialMagLevel && s.Level <= MaxMagLevel &&
        s.IQ >= 0 && s.IQ <= MaxMagIQ && s.Synchro >= 0 && s.Synchro <= MaxMagSynchro &&
        s.PB != null && s.PB.Length <= MaxPhotonBlasts &&
        s.PB.All(x => x >= 0 && x < PhotonBlastNames.Length) &&
        s.PB.Distinct().Count() == s.PB.Length && catalog.TryGetProperty($"02{s.Form:X2}", out _);

    // Preserve the fallback for older saves without valid batch metadata.
    internal static (int[] Sizes, string[] Names) GetBatches(SavedMag save)
    {
        if (save.BatchSizes != null && save.BatchNames != null &&
            save.BatchSizes.Length == save.BatchNames.Length &&
            save.BatchSizes.All(x => x > 0) &&
            save.BatchSizes.Sum(x => (long)x) == save.History.Length &&
            save.BatchNames.All(x => !string.IsNullOrWhiteSpace(x)))
            return (save.BatchSizes, save.BatchNames);

        var names = save.History.Select(entry =>
        {
            int first = entry.IndexOf(". ", StringComparison.Ordinal);
            int last = entry.IndexOf(" — Lv", StringComparison.Ordinal);
            return first >= 0 && last > first + 2 ? entry.Substring(first + 2, last - first - 2) : entry;
        }).ToArray();
        return (Enumerable.Repeat(1, names.Length).ToArray(), names);
    }
}
