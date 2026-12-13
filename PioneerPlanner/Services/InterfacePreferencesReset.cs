using System;
using System.IO;

namespace PioneerPlanner.Services;

// Reset only explicitly named preference files; never remove a directory or game data.
internal static class InterfacePreferencesReset
{
    internal static bool DeleteFile(string path)
    {
        try
        {
            File.Delete(path); // A missing file is already at its default state.
            return true;
        }
        catch (DirectoryNotFoundException) { return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
