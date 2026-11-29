using Unarchived.Core.Models;

namespace Unarchived.Core.Tests;

/// <summary>Small builders shared by the tests.</summary>
internal static class TestData
{
    private static int _next;

    /// <summary>A fake SHA-256 hex string, unique per call unless a seed is given.</summary>
    public static string Hash(string? seed = null) =>
        (seed ?? Interlocked.Increment(ref _next).ToString()).PadLeft(64, '0');

    public static Photo Photo(string? hash = null, string? path = null, string title = "Photo",
        PhotoType type = PhotoType.Landscape, int hearts = 0, params string[] tags)
    {
        string h = hash ?? Hash();
        var photo = PhotoFactory.Create(type, path ?? $@"C:\Photos\{h[^8..]}.jpg", h, title, new FavoriteCounter(hearts));
        photo.SetTags(tags);
        return photo;
    }
}

/// <summary>A file probe where only the listed paths are missing.</summary>
internal sealed class FakeFileProbe(params string[] missing) : IFileProbe
{
    private readonly HashSet<string> _missing = new(missing, StringComparer.OrdinalIgnoreCase);

    public bool Exists(string path) => !_missing.Contains(path);
}
