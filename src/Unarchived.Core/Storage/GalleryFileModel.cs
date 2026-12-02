namespace Unarchived.Core.Storage;

// The shape of gallery.dat once decrypted. Kept separate from the models so the models can
// validate everything on the way in, and so a bad value in the file is caught as "corrupt".
// The app mode is deliberately absent: the app always starts in Owner mode.

internal sealed class GalleryFileModel
{
    public int Version { get; set; } = 1;
    public SettingsFileModel? Settings { get; set; }
    public ProfileFileModel? Profile { get; set; }
    public List<ThemeFileModel>? CustomThemes { get; set; }
    public List<ExhibitFileModel>? Exhibits { get; set; }
}

internal sealed class SettingsFileModel
{
    public bool DarkMode { get; set; } = true;
    public bool ShowProfileCardAtEnd { get; set; } = true;
    public bool ShowContactDetails { get; set; } = true;
    public bool ShowQrCodeInShowcase { get; set; }
    public int UiScalePercent { get; set; } = Models.AppSettings.DefaultUiScale;
    public bool AnimationsEnabled { get; set; } = true;
    public bool AttractLoopEnabled { get; set; } = true;
}

internal sealed class ProfileFileModel
{
    public string? Name { get; set; }
    public string? Bio { get; set; }
    public List<string>? Specialties { get; set; }
    public string? Email { get; set; }
    public string? SocialLink { get; set; }
    public string? Website { get; set; }
    public string? AvatarPath { get; set; }
    public bool IsSaved { get; set; }
}

internal sealed class ThemeFileModel
{
    public string? Name { get; set; }
    public string? AccentColor { get; set; }
}

internal sealed class ExhibitFileModel
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? ThemeName { get; set; }
    public bool ShowCaptions { get; set; } = true;
    public bool AmbientBackdrop { get; set; } = true;
    public bool VisitorFavorites { get; set; } = true;
    public List<PhotoFileModel>? Photos { get; set; }
}

internal sealed class PhotoFileModel
{
    public Guid Id { get; set; }
    public string? Type { get; set; }
    public string? Title { get; set; }
    public string? Caption { get; set; }
    public string? Story { get; set; }
    public string? FilePath { get; set; }
    public string? ContentHash { get; set; }
    public List<string>? Tags { get; set; }
    public CameraFileModel? Camera { get; set; }
    public List<string>? DominantColors { get; set; }
    public int Hearts { get; set; }
    public int Rotation { get; set; }
}

internal sealed class CameraFileModel
{
    public string? Aperture { get; set; }
    public int? Iso { get; set; }
    public string? ShutterSpeed { get; set; }
    public string? FocalLength { get; set; }
}
