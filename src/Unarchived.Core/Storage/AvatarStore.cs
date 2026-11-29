using Unarchived.Core.Imaging;
using Unarchived.Core.Rules;

namespace Unarchived.Core.Storage;

/// <summary>
/// Keeps the profile avatar in <c>AppData\Local\Unarchived\Profile</c> (JPG or PNG only).
/// The chosen file is copied; the original is never touched.
/// </summary>
public sealed class AvatarStore
{
    public AvatarStore(string profileFolder)
    {
        Folder = Path.GetFullPath(profileFolder);
    }

    public string Folder { get; }

    /// <summary>
    /// Copies a new avatar in and returns its path. The previous avatar copy (if it lives in the
    /// Profile folder) is deleted after the new one is in place.
    /// </summary>
    public string Save(string sourcePath, string? previousAvatarPath)
    {
        string source = PhotoRules.ValidateImportPath(sourcePath);
        string name = PhotoRules.GetFileName(source);

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(source);
            using var check = ImageLoader.FromBytes(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
        {
            throw new InvalidPhotoException($"'{name}' isn't a readable photo.", Fields.FilePath);
        }

        Directory.CreateDirectory(Folder);
        string copy = Path.Combine(Folder, $"avatar-{Guid.NewGuid():N}{PhotoRules.GetExtension(source).ToLowerInvariant()}");
        AtomicFile.WriteAllBytes(copy, bytes);

        if (IsInFolder(previousAvatarPath) && File.Exists(previousAvatarPath))
            File.Delete(previousAvatarPath!);

        return copy;
    }

    private bool IsInFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;
        string folder = Folder.EndsWith(Path.DirectorySeparatorChar) ? Folder : Folder + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(folder, StringComparison.OrdinalIgnoreCase);
    }
}
