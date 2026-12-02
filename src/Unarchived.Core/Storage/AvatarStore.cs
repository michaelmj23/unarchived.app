using System.Drawing;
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

    /// <summary>Side length, in pixels, of a cropped avatar (it is square).</summary>
    public const int CroppedSize = 512;

    /// <summary>
    /// Saves just the chosen part of a photo as the avatar: a square PNG in the Profile folder.
    /// <paramref name="region"/> is the part to keep, as fractions of the photo's width and height
    /// (0 to 1). The original file is only read. The previous avatar copy is deleted afterwards.
    /// </summary>
    public string SaveCropped(string sourcePath, RectangleF region, string? previousAvatarPath)
    {
        string source = PhotoRules.ValidateImportPath(sourcePath);
        string name = PhotoRules.GetFileName(source);
        const float slack = 0.001f;
        if (region.Width <= 0 || region.Height <= 0 || region.X < -slack || region.Y < -slack
            || region.Right > 1 + slack || region.Bottom > 1 + slack)
        {
            throw new RuleViolationException(RuleMessages.CropRegionInvalid);
        }

        Bitmap photo;
        try
        {
            photo = ImageLoader.Load(source);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
        {
            throw new InvalidPhotoException($"'{name}' isn't a readable photo.", Fields.FilePath);
        }

        byte[] png;
        using (photo)
        {
            var crop = new RectangleF(
                Math.Max(0, region.X) * photo.Width,
                Math.Max(0, region.Y) * photo.Height,
                Math.Min(region.Width, 1 - Math.Max(0, region.X)) * photo.Width,
                Math.Min(region.Height, 1 - Math.Max(0, region.Y)) * photo.Height);
            int size = Math.Max(1, Math.Min(CroppedSize, (int)Math.Round(Math.Min(crop.Width, crop.Height))));

            using var avatar = new Bitmap(size, size);
            using (var g = Graphics.FromImage(avatar))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                using var edges = new System.Drawing.Imaging.ImageAttributes();
                edges.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(photo, new Rectangle(0, 0, size, size), crop.X, crop.Y, crop.Width, crop.Height, GraphicsUnit.Pixel, edges);
            }
            using var stream = new MemoryStream();
            avatar.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            png = stream.ToArray();
        }

        Directory.CreateDirectory(Folder);
        string copy = Path.Combine(Folder, $"avatar-{Guid.NewGuid():N}.png");
        AtomicFile.WriteAllBytes(copy, png);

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
