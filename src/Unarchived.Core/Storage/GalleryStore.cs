using System.Globalization;
using System.Text.Json;
using Unarchived.Core.Abstractions;
using Unarchived.Core.Models;

namespace Unarchived.Core.Storage;

/// <summary>What happened when the gallery was loaded.</summary>
/// <param name="Gallery">The loaded gallery, or an empty one. Always in Owner mode.</param>
/// <param name="IsFirstLaunch">True when there was no save file yet.</param>
/// <param name="BackupPath">Set when the file couldn't be read and was backed up; the app starts empty.</param>
public sealed record GalleryLoadResult(Gallery Gallery, bool IsFirstLaunch, string? BackupPath)
{
    public bool WasCorrupt => BackupPath is not null;
}

/// <summary>
/// Saves and loads <c>gallery.dat</c>: the whole gallery as JSON, encrypted with DPAPI (checklist 3.5).
/// </summary>
public sealed class GalleryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private readonly string _filePath;
    private readonly IDataProtector _protector;
    private readonly IClock _clock;

    public GalleryStore(string filePath, IDataProtector? protector = null, IClock? clock = null)
    {
        _filePath = Path.GetFullPath(filePath);
        _protector = protector ?? DpapiProtector.Instance;
        _clock = clock ?? SystemClock.Instance;
    }

    public string FilePath => _filePath;

    /// <summary>
    /// Loads the gallery. No file: an empty gallery and no backup. An unreadable or corrupt file
    /// (can't decrypt, bad JSON, unknown photo type, blank exhibit name, negative hearts, or any
    /// other broken rule) is copied to <c>gallery-backup-YYYYMMDD-HHMMSS.dat</c> next to it, left
    /// untouched, and the app starts empty. Duplicate photos inside one exhibit are skipped.
    /// </summary>
    public GalleryLoadResult Load()
    {
        if (!File.Exists(_filePath))
            return new GalleryLoadResult(new Gallery(), IsFirstLaunch: true, BackupPath: null);

        try
        {
            byte[] encrypted = File.ReadAllBytes(_filePath);
            byte[] json = _protector.Unprotect(encrypted);
            var model = JsonSerializer.Deserialize<GalleryFileModel>(json, JsonOptions)
                ?? throw new JsonException("The save file is empty.");
            return new GalleryLoadResult(FromFileModel(model), IsFirstLaunch: false, BackupPath: null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            string backup = BackUpUnreadableFile();
            return new GalleryLoadResult(new Gallery(), IsFirstLaunch: false, BackupPath: backup);
        }
    }

    /// <summary>Encrypts and writes the gallery, replacing the old file in one step.</summary>
    public void Save(Gallery gallery)
    {
        ArgumentNullException.ThrowIfNull(gallery);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(ToFileModel(gallery), JsonOptions);
        AtomicFile.WriteAllBytes(_filePath, _protector.Protect(json));
    }

    private string BackUpUnreadableFile()
    {
        string folder = Path.GetDirectoryName(_filePath)!;
        string stamp = _clock.UtcNow.ToLocalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string backup = Path.Combine(folder, $"gallery-backup-{stamp}.dat");
        for (int n = 2; File.Exists(backup); n++)
            backup = Path.Combine(folder, $"gallery-backup-{stamp}-{n}.dat");

        File.Copy(_filePath, backup);
        return backup;
    }

    // ---- File model → gallery -------------------------------------------------------------

    private static Gallery FromFileModel(GalleryFileModel model)
    {
        var gallery = new Gallery();

        var s = model.Settings ?? new SettingsFileModel();
        gallery.Settings.DarkMode = s.DarkMode;
        gallery.Settings.ShowProfileCardAtEnd = s.ShowProfileCardAtEnd;
        gallery.Settings.ShowContactDetails = s.ShowContactDetails;
        gallery.Settings.ShowQrCodeInShowcase = s.ShowQrCodeInShowcase;
        // A cosmetic value isn't worth losing the gallery over: an unknown scale falls back to 100%.
        gallery.Settings.UiScalePercent = AppSettings.UiScales.Contains(s.UiScalePercent) ? s.UiScalePercent : AppSettings.DefaultUiScale;
        gallery.Settings.AnimationsEnabled = s.AnimationsEnabled;
        gallery.Settings.AttractLoopEnabled = s.AttractLoopEnabled;
        // Mode is never read: a new Gallery is always in Owner mode.

        if (model.Profile is { } p)
            LoadProfile(gallery.Profile, p);

        foreach (var t in model.CustomThemes ?? [])
            gallery.AddTheme(t.Name, t.AccentColor);

        foreach (var e in model.Exhibits ?? [])
        {
            var exhibit = gallery.AddLoadedExhibit(e.Name ?? "", e.ThemeName, e.Id == Guid.Empty ? Guid.NewGuid() : e.Id);
            exhibit.ShowCaptions = e.ShowCaptions;
            exhibit.AmbientBackdrop = e.AmbientBackdrop;
            exhibit.VisitorFavorites = e.VisitorFavorites;

            foreach (var ph in e.Photos ?? [])
                exhibit.TryAddLoadedPhoto(LoadPhoto(ph));
        }

        return gallery;
    }

    private static void LoadProfile(Photographer profile, ProfileFileModel p)
    {
        if (!string.IsNullOrWhiteSpace(p.Name))
            profile.Name = p.Name;
        profile.Bio = p.Bio ?? "";
        profile.Specialties = p.Specialties ?? [];
        profile.Email = p.Email ?? "";
        profile.RestoreSavedLinks(p.SocialLink, p.Website); // older, looser links are kept and flagged
        profile.AvatarPath = p.AvatarPath;
        profile.RestoreSaved(p.IsSaved);
    }

    private static Photo LoadPhoto(PhotoFileModel p)
    {
        PhotoType type = PhotoFactory.ParseType(p.Type);
        var photo = PhotoFactory.Create(
            type,
            p.FilePath ?? "",
            p.ContentHash ?? "",
            p.Title ?? "",
            new FavoriteCounter(p.Hearts),
            p.Id == Guid.Empty ? Guid.NewGuid() : p.Id);

        photo.Caption = p.Caption ?? "";
        photo.Story = p.Story ?? "";
        photo.SetTags(p.Tags ?? []);
        photo.DominantColors = p.DominantColors ?? [];
        photo.Rotation = p.Rotation;
        if (p.Camera is { } c)
        {
            photo.Camera = CameraSettings.Parse(
                c.Aperture,
                c.Iso?.ToString(CultureInfo.InvariantCulture),
                c.ShutterSpeed,
                c.FocalLength);
        }
        return photo;
    }

    // ---- Gallery → file model -------------------------------------------------------------

    private static GalleryFileModel ToFileModel(Gallery gallery) => new()
    {
        Settings = new SettingsFileModel
        {
            DarkMode = gallery.Settings.DarkMode,
            ShowProfileCardAtEnd = gallery.Settings.ShowProfileCardAtEnd,
            ShowContactDetails = gallery.Settings.ShowContactDetails,
            ShowQrCodeInShowcase = gallery.Settings.ShowQrCodeInShowcase,
            UiScalePercent = gallery.Settings.UiScalePercent,
            AnimationsEnabled = gallery.Settings.AnimationsEnabled,
            AttractLoopEnabled = gallery.Settings.AttractLoopEnabled,
        },
        Profile = new ProfileFileModel
        {
            Name = gallery.Profile.Name,
            Bio = gallery.Profile.Bio,
            Specialties = [.. gallery.Profile.Specialties],
            Email = gallery.Profile.Email,
            SocialLink = gallery.Profile.SocialLink,
            Website = gallery.Profile.Website,
            AvatarPath = gallery.Profile.AvatarPath,
            IsSaved = gallery.Profile.IsSaved,
        },
        CustomThemes = gallery.CustomThemes
            .Select(t => new ThemeFileModel { Name = t.Name, AccentColor = t.AccentColor })
            .ToList(),
        Exhibits = gallery.Exhibits.Select(e => new ExhibitFileModel
        {
            Id = e.Id,
            Name = e.Name,
            ThemeName = e.ThemeName,
            ShowCaptions = e.ShowCaptions,
            AmbientBackdrop = e.AmbientBackdrop,
            VisitorFavorites = e.VisitorFavorites,
            Photos = e.Photos.Select(ToFileModel).ToList(),
        }).ToList(),
    };

    private static PhotoFileModel ToFileModel(Photo p) => new()
    {
        Id = p.Id,
        Type = p.Type.ToString(),
        Title = p.Title,
        Caption = p.Caption,
        Story = p.Story,
        FilePath = p.FilePath,
        ContentHash = p.ContentHash,
        Tags = [.. p.Tags],
        Camera = p.Camera.IsEmpty ? null : new CameraFileModel
        {
            Aperture = p.Camera.Aperture,
            Iso = p.Camera.Iso,
            ShutterSpeed = p.Camera.ShutterSpeed,
            FocalLength = p.Camera.FocalLength,
        },
        DominantColors = [.. p.DominantColors],
        Hearts = p.Hearts.Count,
        Rotation = p.Rotation,
    };
}
