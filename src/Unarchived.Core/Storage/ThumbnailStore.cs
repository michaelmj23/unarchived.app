using System.Drawing;
using System.Drawing.Imaging;
using Unarchived.Core.Imaging;

namespace Unarchived.Core.Storage;

/// <summary>
/// Small saved previews of the photo copies, in Photos\Thumbs. Grids, cards and filmstrips load
/// these instead of decoding the full photo every time, which is about 20 times faster.
/// <para>
/// A preview is named after its copy (<c>Photos\abc.jpg</c> → <c>Photos\Thumbs\abc.jpg</c>), so a
/// copy reused by several photos has one preview. JPG copies get a JPG preview; PNG copies get a
/// PNG preview so transparency is kept. Previews are only a speed-up: a missing, old or unreadable
/// one is simply made again from the copy.
/// </para>
/// </summary>
public sealed class ThumbnailStore
{
    /// <summary>Longest side of a saved preview, in pixels.</summary>
    public const int Size = 480;

    private const long JpegQuality = 85;

    public ThumbnailStore(string photosFolder)
    {
        PhotosFolder = Path.GetFullPath(photosFolder).TrimEnd(Path.DirectorySeparatorChar);
        Folder = Path.Combine(PhotosFolder, "Thumbs");
    }

    /// <summary>The Photos folder whose copies get previews.</summary>
    public string PhotosFolder { get; }

    /// <summary>Where the previews are saved (Photos\Thumbs).</summary>
    public string Folder { get; }

    /// <summary>
    /// The preview's path for a copy, or null when the path isn't a copy directly inside the
    /// Photos folder (for example the avatar, or a preview itself).
    /// </summary>
    public string? PathFor(string? copyPath)
    {
        if (string.IsNullOrWhiteSpace(copyPath))
            return null;
        string full = Path.GetFullPath(copyPath);
        if (!string.Equals(Path.GetDirectoryName(full), PhotosFolder, StringComparison.OrdinalIgnoreCase))
            return null;
        string ext = string.Equals(Path.GetExtension(full), ".png", StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg";
        return Path.Combine(Folder, Path.GetFileNameWithoutExtension(full) + ext);
    }

    /// <summary>True when the copy has a saved preview that is at least as new as the copy.</summary>
    public bool HasCurrent(string? copyPath)
    {
        string? thumb = PathFor(copyPath);
        if (thumb is null || !File.Exists(thumb) || !File.Exists(copyPath))
            return false;
        return File.GetLastWriteTimeUtc(thumb) >= File.GetLastWriteTimeUtc(copyPath!);
    }

    /// <summary>Loads the saved preview, or returns null when there isn't a current, readable one.</summary>
    public Bitmap? TryLoad(string? copyPath)
    {
        if (!HasCurrent(copyPath))
            return null;
        return ImageLoader.TryLoad(PathFor(copyPath)!);
    }

    /// <summary>
    /// Makes the preview from the copy, saves it, and returns it (the caller owns it). Returns null
    /// when the copy is missing or unreadable. Saving is best effort: if the preview can't be
    /// written, the shrunk image is still returned.
    /// </summary>
    public Bitmap? Create(string? copyPath)
    {
        string? thumb = PathFor(copyPath);
        if (thumb is null)
            return null;
        Bitmap small;
        try
        {
            small = ImageLoader.Decode(File.ReadAllBytes(copyPath!), image => ImageLoader.Shrink(image, Size));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
        TrySave(copyPath!, Encode(small, thumb));
        return small;
    }

    /// <summary>Loads the saved preview, making (and saving) it first if needed.</summary>
    public Bitmap? LoadOrCreate(string? copyPath) => TryLoad(copyPath) ?? Create(copyPath);

    /// <summary>Encodes a shrunk image the way it is saved for this copy (JPG or PNG).</summary>
    public byte[] EncodeFor(string copyPath, Image small) =>
        Encode(small, PathFor(copyPath) ?? throw new ArgumentException("Not a copy in the Photos folder.", nameof(copyPath)));

    /// <summary>
    /// Writes a preview, replacing any old one. Written to a temporary file and moved into place, so
    /// a reader never sees half a file. Returns false (and leaves things as they were) on failure.
    /// </summary>
    public bool TrySave(string copyPath, byte[] encoded)
    {
        string? thumb = PathFor(copyPath);
        if (thumb is null)
            return false;
        string temp = thumb + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(temp, encoded);
            File.Move(temp, thumb, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            return false;
        }
    }

    /// <summary>Deletes the copy's preview, if there is one.</summary>
    public void Delete(string? copyPath)
    {
        string? thumb = PathFor(copyPath);
        if (thumb is not null)
            TryDelete(thumb);
    }

    /// <summary>
    /// Makes previews for copies that don't have a current one (photos added before previews were
    /// saved). Returns how many were made. Stops early when <paramref name="cancel"/> is set.
    /// </summary>
    public int Backfill(IEnumerable<string> copyPaths, CancellationToken cancel = default)
    {
        int made = 0;
        foreach (string path in copyPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (cancel.IsCancellationRequested)
                break;
            if (PathFor(path) is null || HasCurrent(path) || !File.Exists(path))
                continue;
            using Bitmap? small = Create(path);
            if (small is not null && HasCurrent(path))
                made++;
        }
        return made;
    }

    private static byte[] Encode(Image small, string thumbPath)
    {
        using var stream = new MemoryStream();
        if (thumbPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            small.Save(stream, ImageFormat.Png);
        }
        else
        {
            ImageCodecInfo jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(Encoder.Quality, JpegQuality);
            small.Save(stream, jpeg, parameters);
        }
        return stream.ToArray();
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover preview is harmless: it is replaced or ignored next time.
        }
    }
}
