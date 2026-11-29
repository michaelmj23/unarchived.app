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
