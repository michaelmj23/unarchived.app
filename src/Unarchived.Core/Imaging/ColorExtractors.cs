using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace Unarchived.Core.Imaging;

/// <summary>Picks representative colors from an image, as hex values like #2F80D9.</summary>
public interface IColorExtractor
{
    IReadOnlyList<string> Extract(Image image, int count = 4);
}

/// <summary>
/// The four most common colors. The image is first shrunk to a small thumbnail so large photos
/// stay fast; similar colors are grouped, and each group's average is returned, most common first.
/// </summary>
public sealed class DominantColorExtractor : IColorExtractor
{
    private const int SampleSize = 48;

    public IReadOnlyList<string> Extract(Image image, int count = 4)
    {
        ArgumentNullException.ThrowIfNull(image);
        using var sample = ColorSampling.Shrink(image, SampleSize);

        // Group by the top 4 bits of each channel (16 levels per channel).
        var groups = new Dictionary<int, (int Count, long R, long G, long B)>();
        foreach (Color c in ColorSampling.Pixels(sample))
        {
            int key = (c.R >> 4) << 8 | (c.G >> 4) << 4 | (c.B >> 4);
            groups.TryGetValue(key, out var g);
            groups[key] = (g.Count + 1, g.R + c.R, g.G + c.G, g.B + c.B);
        }

        return groups.Values
            .OrderByDescending(g => g.Count)
            .Take(count)
            .Select(g => ColorSampling.ToHex((int)(g.R / g.Count), (int)(g.G / g.Count), (int)(g.B / g.Count)))
            .ToList();
    }
}

/// <summary>A single color: the average of every pixel. A simpler alternative to <see cref="DominantColorExtractor"/>.</summary>
public sealed class AverageColorExtractor : IColorExtractor
{
    public IReadOnlyList<string> Extract(Image image, int count = 4)
    {
        ArgumentNullException.ThrowIfNull(image);
        using var sample = ColorSampling.Shrink(image, 16);
        long r = 0, g = 0, b = 0, n = 0;
        foreach (Color c in ColorSampling.Pixels(sample))
        {
            r += c.R;
            g += c.G;
            b += c.B;
            n++;
        }
        return n == 0 || count < 1 ? [] : [ColorSampling.ToHex((int)(r / n), (int)(g / n), (int)(b / n))];
    }
}

internal static class ColorSampling
{
    public static Bitmap Shrink(Image image, int size)
    {
        var small = new Bitmap(size, size);
        using var g = Graphics.FromImage(small);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        // Mirror the edges while sampling; otherwise GDI+ blends the border with transparent
        // black and every color comes out slightly darker.
        using var attributes = new ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(image, new Rectangle(0, 0, size, size), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
        return small;
    }

    /// <summary>Every mostly-opaque pixel.</summary>
    public static IEnumerable<Color> Pixels(Bitmap bitmap)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color c = bitmap.GetPixel(x, y);
                if (c.A >= 128)
                    yield return c;
            }
        }
    }

    public static string ToHex(int r, int g, int b) =>
        string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");
}
