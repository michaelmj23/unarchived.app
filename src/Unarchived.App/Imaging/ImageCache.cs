using System.Drawing.Drawing2D;
using Unarchived.Core.Imaging;

namespace Unarchived.App.Imaging;

/// <summary>
/// Scaled copies of photos, cached so large folders stay fast. Files are read into memory and
/// released immediately (never locked). Cached bitmaps are shared: callers must not dispose them.
/// </summary>
public static class ImageCache
{
    /// <summary>Longest side for grid and card thumbnails.</summary>
    public const int Thumbnail = 480;

    /// <summary>Longest side for full-screen viewing.</summary>
    public const int Display = 2400;

    private const int MaxThumbnails = 400;
    private const int MaxDisplay = 6;

    private static readonly Dictionary<(string Path, int Size), Bitmap> Cache = [];
    private static readonly LinkedList<(string Path, int Size)> Order = new();

    /// <summary>The image scaled so its longest side is at most <paramref name="maxSide"/>, or null when the file is missing or unreadable.</summary>
    public static Bitmap? Get(string? path, int maxSide = Thumbnail)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var key = (Path.GetFullPath(path), maxSide);
        if (Cache.TryGetValue(key, out Bitmap? hit))
        {
            Order.Remove(key);
            Order.AddFirst(key);
            return hit;
        }

        using Bitmap? full = ImageLoader.TryLoad(key.Item1);
        if (full is null)
            return null;

        Bitmap scaled = Shrink(full, maxSide);
        Cache[key] = scaled;
        Order.AddFirst(key);
        Evict(maxSide == Display ? MaxDisplay : MaxThumbnails, maxSide);
        return scaled;
    }

    /// <summary>Drops cached copies of a file (after it was replaced or deleted).</summary>
    public static void Forget(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;
        string full = Path.GetFullPath(path);
        foreach (var key in Cache.Keys.Where(k => string.Equals(k.Path, full, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            Cache[key].Dispose();
            Cache.Remove(key);
            Order.Remove(key);
        }
    }

    private static Bitmap Shrink(Bitmap source, int maxSide)
    {
        double scale = Math.Min(1.0, (double)maxSide / Math.Max(source.Width, source.Height));
        int w = Math.Max(1, (int)Math.Round(source.Width * scale));
        int h = Math.Max(1, (int)Math.Round(source.Height * scale));
        var result = new Bitmap(w, h);
        using var g = Graphics.FromImage(result);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var attributes = new System.Drawing.Imaging.ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        return result;
    }

    private static void Evict(int limit, int size)
    {
        var sameSize = Order.Where(k => k.Size == size).ToList();
        for (int i = limit; i < sameSize.Count; i++)
        {
            var key = sameSize[i];
            Cache[key].Dispose();
            Cache.Remove(key);
            Order.Remove(key);
        }
    }
}
