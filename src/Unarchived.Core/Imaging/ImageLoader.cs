using System.Drawing;
using System.Runtime.InteropServices;

namespace Unarchived.Core.Imaging;

/// <summary>
/// Loads images without locking the file: the bytes are read into memory, the file is released,
/// and a standalone bitmap is returned. Callers own (and must dispose) the result.
/// </summary>
public static class ImageLoader
{
    /// <summary>Loads an image from disk. Throws when the file is missing or isn't a readable image.</summary>
    public static Bitmap Load(string path) => FromBytes(File.ReadAllBytes(path));

    /// <summary>Decodes image bytes. Throws <see cref="ArgumentException"/> when they aren't a readable image.</summary>
    public static Bitmap FromBytes(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
        // Copy into a bitmap that doesn't depend on the stream staying open.
        return new Bitmap(image);
    }

    /// <summary>Loads an image, or returns null when the file is missing or unreadable.</summary>
    public static Bitmap? TryLoad(string path)
    {
        try
        {
            return Load(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException or ExternalException)
        {
            return null;
        }
    }

    /// <summary>
    /// A high-quality copy whose longest side is at most <paramref name="maxSide"/> (never enlarged).
    /// The caller owns the result.
    /// </summary>
    public static Bitmap Shrink(Image source, int maxSide)
    {
        ArgumentNullException.ThrowIfNull(source);
        double scale = Math.Min(1.0, (double)maxSide / Math.Max(source.Width, source.Height));
        if (scale < 0.25)
        {
            // Big reductions: a quick bilinear pass to about twice the size first, then the
            // high-quality pass. Looks the same and is about 2.5 times faster on camera photos.
            using Bitmap halfway = Resize(source, scale * 2, System.Drawing.Drawing2D.InterpolationMode.Bilinear);
            return Resize(halfway, (double)maxSide / Math.Max(halfway.Width, halfway.Height),
                System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic);
        }
        return Resize(source, scale, System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic);
    }

    /// <summary>
    /// Decodes image bytes and hands the image to <paramref name="use"/> without making the extra
    /// full-size copy that <see cref="FromBytes"/> makes. The image is only valid inside the call.
    /// </summary>
    public static T Decode<T>(byte[] bytes, Func<Image, T> use)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
        return use(image);
    }

    private static Bitmap Resize(Image source, double scale, System.Drawing.Drawing2D.InterpolationMode mode)
    {
        scale = Math.Min(1.0, scale);
        int w = Math.Max(1, (int)Math.Round(source.Width * scale));
        int h = Math.Max(1, (int)Math.Round(source.Height * scale));
        var result = new Bitmap(w, h);
        using var g = Graphics.FromImage(result);
        g.InterpolationMode = mode;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        using var attributes = new System.Drawing.Imaging.ImageAttributes();
        attributes.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
        g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        return result;
    }

    /// <summary>
    /// Returns a copy turned by the saved rotation (0, 90, 180 or 270 degrees clockwise).
    /// The file itself is never changed.
    /// </summary>
    public static Bitmap Rotated(Image source, int degrees)
    {
        var copy = new Bitmap(source);
        copy.RotateFlip(degrees switch
        {
            90 => RotateFlipType.Rotate90FlipNone,
            180 => RotateFlipType.Rotate180FlipNone,
            270 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone,
        });
        return copy;
    }
}
