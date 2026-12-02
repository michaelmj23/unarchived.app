using System.Security.Cryptography;
using Unarchived.Core.Imaging;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;

namespace Unarchived.Core.Storage;

/// <summary>One photo copied (or reused) by an import.</summary>
/// <param name="SourcePath">The original file the owner picked. Never changed.</param>
/// <param name="CopyPath">The exact copy in the Photos folder.</param>
/// <param name="ContentHash">SHA-256 of the bytes (lowercase hex).</param>
/// <param name="IsNewCopy">False when an identical copy already existed and was reused.</param>
/// <param name="DominantColors">Up to four hex colors, worked out at import.</param>
public sealed record StoredPhoto(
    string SourcePath,
    string CopyPath,
    string ContentHash,
    bool IsNewCopy,
    IReadOnlyList<string> DominantColors)
{
    /// <summary>Camera settings read from the file's EXIF data (blank when it has none).</summary>
    public CameraSettings Camera { get; init; } = CameraSettings.Empty;
}

/// <summary>
/// The Photos folder (checklist 3.5). Each imported photo is stored as an exact byte-for-byte copy
/// named with a random ID plus its original extension. No compression or re-encoding. An identical
/// copy (same SHA-256) is reused. Original files are only ever read, never changed or deleted.
/// </summary>
public sealed class PhotoStore
{
    private readonly IColorExtractor _colors;
    private readonly Dictionary<string, string> _copyByHash = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _indexedPaths = new(StringComparer.OrdinalIgnoreCase);
    private bool _folderScanned;

    public PhotoStore(string photosFolder, IColorExtractor? colorExtractor = null)
    {
        Folder = Path.GetFullPath(photosFolder);
        _colors = colorExtractor ?? new DominantColorExtractor();
    }

    public string Folder { get; }

    /// <summary>
    /// Tells the store which copies the gallery already knows about, so it doesn't have to
    /// re-hash them to find duplicates. Call once after loading the gallery.
    /// </summary>
    public void RegisterKnownCopies(IEnumerable<Photo> photos)
    {
        foreach (Photo p in photos)
        {
            if (IsInStore(p.FilePath) && File.Exists(p.FilePath))
                Remember(p.ContentHash, p.FilePath);
        }
    }

    /// <summary>Imports one photo. See <see cref="ImportBatch"/>.</summary>
    public StoredPhoto Import(string sourcePath) => ImportBatch([sourcePath])[0];

    /// <summary>
    /// Copies a batch of photos into the Photos folder. Every file must be a readable JPG or PNG.
    /// If any file fails, the whole batch is cancelled: copies made by this batch are deleted and
    /// an <see cref="InvalidPhotoException"/> explains which file failed. Nothing is half-added.
    /// </summary>
    /// <param name="progress">Receives the number of files finished so far.</param>
    public IReadOnlyList<StoredPhoto> ImportBatch(IReadOnlyList<string> sourcePaths, IProgress<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(sourcePaths);
        // Check every path up front so an obviously bad file cancels the batch before any copying.
        var paths = sourcePaths.Select(PhotoRules.ValidateImportPath).ToList();

        var results = new List<StoredPhoto>();
        try
        {
            Directory.CreateDirectory(Folder);
            for (int i = 0; i < paths.Count; i++)
            {
                results.Add(CopyOne(paths[i]));
                progress?.Report(i + 1);
            }
            return results;
        }
        catch
        {
            foreach (StoredPhoto made in results.Where(r => r.IsNewCopy))
                DeleteCopy(made.CopyPath);
            throw;
        }
    }

    /// <summary>True when the path is inside the Photos folder (so it is a copy, never an original).</summary>
    public bool IsInStore(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;
        string full = Path.GetFullPath(path);
        string folder = Folder.EndsWith(Path.DirectorySeparatorChar) ? Folder : Folder + Path.DirectorySeparatorChar;
        return full.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Deletes a copy from the Photos folder. Refuses any path outside it, so an original file can
    /// never be deleted. A copy that is already gone is fine.
    /// </summary>
    public void DeleteCopy(string copyPath)
    {
        if (!IsInStore(copyPath))
            throw new InvalidOperationException("Only copies inside the Photos folder can be deleted.");

        string full = Path.GetFullPath(copyPath);
        if (File.Exists(full))
            File.Delete(full);

        foreach (var stale in _copyByHash.Where(kv => string.Equals(kv.Value, full, StringComparison.OrdinalIgnoreCase)).ToList())
            _copyByHash.Remove(stale.Key);
    }

    /// <summary>SHA-256 of a file's bytes, as lowercase hex.</summary>
    public static string ComputeHash(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private StoredPhoto CopyOne(string sourcePath)
    {
        string name = PhotoRules.GetFileName(sourcePath);
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(sourcePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidPhotoException($"'{name}' couldn't be opened. Nothing from this batch was added.", Fields.FilePath);
        }

        string hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        IReadOnlyList<string> colors = ReadColors(bytes, name);
        CameraSettings camera = ExifReader.ReadCamera(bytes);

        string? existing = FindCopy(hash);
        if (existing is not null)
            return new StoredPhoto(sourcePath, existing, hash, IsNewCopy: false, colors) { Camera = camera };

        string ext = PhotoRules.GetExtension(sourcePath).ToLowerInvariant();
        string copyPath = Path.Combine(Folder, $"{Guid.NewGuid():N}{ext}");
        try
        {
            using (var output = new FileStream(copyPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(bytes);
                output.Flush(flushToDisk: true);
            }

            if (!string.Equals(ComputeHash(copyPath), hash, StringComparison.Ordinal))
                throw new IOException("The copy doesn't match the original.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (File.Exists(copyPath))
                File.Delete(copyPath);
            throw new InvalidPhotoException($"'{name}' couldn't be copied. Nothing from this batch was added.", Fields.FilePath);
        }

        Remember(hash, copyPath);
        return new StoredPhoto(sourcePath, copyPath, hash, IsNewCopy: true, colors) { Camera = camera };
    }

    private IReadOnlyList<string> ReadColors(byte[] bytes, string name)
    {
        try
        {
            using var image = ImageLoader.FromBytes(bytes);
            return _colors.Extract(image);
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            throw new InvalidPhotoException($"'{name}' isn't a readable photo. Nothing from this batch was added.", Fields.FilePath);
        }
    }

    private string? FindCopy(string hash)
    {
        if (_copyByHash.TryGetValue(hash, out string? known) && File.Exists(known))
            return known;

        if (!_folderScanned)
        {
            ScanFolder();
            if (_copyByHash.TryGetValue(hash, out known) && File.Exists(known))
                return known;
        }
        return null;
    }

    /// <summary>Hashes copies the gallery didn't register (for example, ones kept after a removal).</summary>
    private void ScanFolder()
    {
        _folderScanned = true;
        if (!Directory.Exists(Folder))
            return;

        foreach (string file in Directory.EnumerateFiles(Folder))
        {
            if (_indexedPaths.Contains(file) || !PhotoRules.IsSupportedImage(file))
                continue;
            try
            {
                Remember(ComputeHash(file), file);
            }
            catch (IOException)
            {
                // Unreadable leftovers are simply not reused.
            }
        }
    }

    private void Remember(string hash, string path)
    {
        string full = Path.GetFullPath(path);
        _copyByHash.TryAdd(hash.ToLowerInvariant(), full);
        _indexedPaths.Add(full);
    }
}
