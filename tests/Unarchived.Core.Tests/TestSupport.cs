using System.Drawing;
using System.Drawing.Imaging;
using Unarchived.Core.Abstractions;

namespace Unarchived.Core.Tests;

/// <summary>A temporary folder deleted after the test.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "unarchived-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Best effort.
        }
    }
}

/// <summary>A clock the test moves by hand.</summary>
internal sealed class FakeClock(DateTimeOffset? start = null) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = start ?? new DateTimeOffset(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);

    public void Advance(TimeSpan by) => UtcNow += by;
}

/// <summary>Color comparisons that allow for rounding when images are resampled.</summary>
internal static class ColorAssert
{
    public static bool IsNear(string expectedHex, string actualHex, int tolerance = 3)
    {
        Color e = ColorTranslator.FromHtml(expectedHex);
        Color a = ColorTranslator.FromHtml(actualHex);
        return Math.Abs(e.R - a.R) <= tolerance && Math.Abs(e.G - a.G) <= tolerance && Math.Abs(e.B - a.B) <= tolerance;
    }

    public static void Near(string expectedHex, string actualHex, int tolerance = 3) =>
        Assert.True(IsNear(expectedHex, actualHex, tolerance), $"Expected a color near {expectedHex} but got {actualHex}.");

    public static void ContainsNear(string expectedHex, IEnumerable<string> actual, int tolerance = 3) =>
        Assert.True(actual.Any(a => IsNear(expectedHex, a, tolerance)),
            $"Expected a color near {expectedHex} in [{string.Join(", ", actual)}].");
}

/// <summary>Writes small real image files.</summary>
internal static class TestImages
{
    /// <summary>A solid-color image. Different colors give different file contents.</summary>
    public static string Write(string path, Color color, int width = 40, int height = 30)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        using var bmp = new Bitmap(width, height);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(color);
        bmp.Save(path, path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? ImageFormat.Png : ImageFormat.Jpeg);
        return path;
    }

    /// <summary>Left half one color, right half another.</summary>
    public static Bitmap TwoTone(Color left, Color right, int width = 100, int height = 60)
    {
        var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        using var l = new SolidBrush(left);
        using var r = new SolidBrush(right);
        g.FillRectangle(l, 0, 0, width / 2, height);
        g.FillRectangle(r, width / 2, 0, width - width / 2, height);
        return bmp;
    }

    /// <summary>A file with an image extension but garbage inside.</summary>
    public static string WriteCorrupt(string path)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77]);
        return path;
    }
}
