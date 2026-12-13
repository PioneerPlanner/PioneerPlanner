using System;
using System.IO;
using System.Text;
using PioneerPlanner.Localization;

namespace PioneerPlanner.Services;

// External files must not replace any app-managed profile file. Internal recovery
// and preference writes use the trusted atomic writer directly.
internal static class SafeUserExport
{
    internal static void Write(string path, string content, Encoding? encoding = null,
        string? profileRoot = null)
    {
        string destination = Path.GetFullPath(path);
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(profileRoot ?? LocalBackupService.Root));
        string prefix = root + Path.DirectorySeparatorChar;
        if (destination.Equals(root, StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(Loc.T("Export.ProtectedPath"));

        // Reject ambiguous Windows path spellings and links, including junctions.
        // A normal external destination remains available even if a linked one is refused.
        string drive = Path.GetPathRoot(destination)!;
        foreach (string part in destination[drive.Length..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            if (part.EndsWith('.') || part.EndsWith(' ') || part.Contains(':'))
                throw new InvalidDataException(Loc.T("Export.UnsafePath"));
        for (string? current = destination; current != null; current = Path.GetDirectoryName(current))
        {
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException(Loc.T("Export.UnsafePath"));
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        ProfileWriteLock.AtomicWrite(destination, content, encoding);
    }
}
