using System;
using System.IO;
using System.Text;

namespace PioneerPlanner.Services;

// Match historical StreamReader BOM support without its replacement fallbacks.
// A malformed input is never silently converted into a different name or JSON.
internal static class StrictSaveText
{
    internal static string Read(string path, long limit, string invalidMessage)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > limit) throw new InvalidDataException(invalidMessage);
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new InvalidDataException(invalidMessage);
        Encoding encoding = new UTF8Encoding(false, true);
        int offset = 0;
        // UTF-32 LE must be checked before UTF-16 LE (shared prefix).
        ReadOnlySpan<byte> prefix = bytes;
        if (prefix.StartsWith(new byte[] { 0xFF, 0xFE, 0, 0 })) { encoding = new UTF32Encoding(false, true, true); offset = 4; }
        else if (prefix.StartsWith(new byte[] { 0, 0, 0xFE, 0xFF })) { encoding = new UTF32Encoding(true, true, true); offset = 4; }
        else if (prefix.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF })) offset = 3;
        else if (prefix.StartsWith(new byte[] { 0xFF, 0xFE })) { encoding = new UnicodeEncoding(false, true, true); offset = 2; }
        else if (prefix.StartsWith(new byte[] { 0xFE, 0xFF })) { encoding = new UnicodeEncoding(true, true, true); offset = 2; }
        try { return encoding.GetString(bytes, offset, bytes.Length - offset); }
        catch (DecoderFallbackException ex) { throw new InvalidDataException(invalidMessage, ex); }
    }
}
