namespace Unarchived.Core.Storage;

/// <summary>
/// Where Unarchived keeps its files (checklist 3.5). The real app uses
/// <c>AppData\Local\Unarchived</c>; tests pass a temporary folder instead.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string root)
    {
        if (string.IsNullOrWhiteSpace(root))
            throw new ArgumentException("A root folder is required.", nameof(root));
        Root = Path.GetFullPath(root);
    }

    /// <summary>The default location: <c>%LOCALAPPDATA%\Unarchived</c>.</summary>
    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Unarchived"));

    public string Root { get; }

    /// <summary>The encrypted gallery: exhibits, photos, themes, settings and profile.</summary>
    public string GalleryFile => Path.Combine(Root, "gallery.dat");

    /// <summary>The encrypted PIN, security question and answer, and lockout state.</summary>
    public string PinFile => Path.Combine(Root, "pin.dat");

    /// <summary>Exact copies of imported photos.</summary>
    public string PhotosFolder => Path.Combine(Root, "Photos");

    /// <summary>The avatar copy.</summary>
    public string ProfileFolder => Path.Combine(Root, "Profile");

    public string ErrorLogsFolder => Path.Combine(Root, "ErrorLogs");

    /// <summary>Creates every folder that is missing.</summary>
    public void EnsureFolders()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(PhotosFolder);
        Directory.CreateDirectory(ProfileFolder);
        Directory.CreateDirectory(ErrorLogsFolder);
    }
}
