using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace PioneerPlanner.Views;

// UI thread only. Cache bundled art, never user-selected files or visual controls.
internal static class PortraitCache
{
    internal const long Budget = 24 * 1024 * 1024;
    internal static long EstimatedBytes { get; private set; }
    private sealed record Entry(string Path, BitmapSource Source, long Bytes);
    private static readonly LinkedList<Entry> Recent = new();
    private static readonly Dictionary<string, LinkedListNode<Entry>> Index = new(StringComparer.OrdinalIgnoreCase);

    internal static BitmapSource Get(string path, Func<string, BitmapSource> load)
    {
        if (Index.TryGetValue(path, out var node))
        {
            Recent.Remove(node);
            Recent.AddFirst(node);
            return node.Value.Source;
        }
        var image = load(path);
        if (!image.IsFrozen) image.Freeze();
        long bytes = (long)image.PixelWidth * image.PixelHeight * Math.Max(4, (image.Format.BitsPerPixel + 7) / 8);
        if (bytes > Budget) return image;
        while (Recent.Last is { } last && (EstimatedBytes + bytes > Budget || Index.Count >= 128))
        {
            EstimatedBytes -= last.Value.Bytes;
            Index.Remove(last.Value.Path);
            Recent.RemoveLast();
        }
        Index[path] = Recent.AddFirst(new Entry(path, image, bytes));
        EstimatedBytes += bytes;
        return image;
    }
}
