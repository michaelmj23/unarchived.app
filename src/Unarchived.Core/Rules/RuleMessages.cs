namespace Unarchived.Core.Rules;

/// <summary>
/// Every user-facing rule message in one place. The quoted ones are fixed by the builder checklist;
/// keep their wording exactly.
/// </summary>
public static class RuleMessages
{
    // Fixed by the checklist.
    public const string EmptyPhotoPath = "Choose a photo file first.";
    public const string UnsupportedImage = "Only JPG and PNG photos are supported.";
    public const string OwnerModeRequired = "Switch to Owner mode to make changes.";
    public const string HeartsExhibitModeOnly = "Hearts can only be added in Exhibit mode.";
    public const string HeartCooldown = "Wait a moment before hearting again.";
    public const string NoShowablePhotos = "Add at least one photo whose file is still available before starting the showcase.";
    public const string UntitledPhoto = "Untitled photo";

    // Photo
    public const string TitleRequired = "Enter a title.";
    public static readonly string TitleTooLong = $"Titles can be at most {Limits.TitleMax} characters.";
    public static readonly string CaptionTooLong = $"Captions can be at most {Limits.CaptionMax} characters.";
    public static readonly string StoryTooLong = $"The story can be at most {Limits.StoryMax} characters.";
    public const string PhotoTypeRequired = "Choose a photo type: Landscape, Portrait or Street.";
    public const string DuplicatePhotoInExhibit = "This photo is already in this exhibit.";
    public const string RotationInvalid = "Rotation must be 0, 90, 180 or 270 degrees.";
    public const string DominantColorsInvalid = "Dominant colors must be up to 4 hex colors like #2F80D9.";
    public const string PhotoNotInExhibit = "That photo is not in this exhibit.";
    public const string PositionOutOfRange = "That position doesn't exist in this exhibit.";

    // Tags
    public const string TagHasSpaces = "Tags can't contain spaces (no spaces).";
    public static readonly string TagTooLong = $"Tags can be at most {Limits.TagMax} characters.";

    // Camera
    public const string ApertureInvalid = "Aperture must look like f/1.8.";
    public static readonly string IsoInvalid = $"ISO must be a whole number from {Limits.IsoMin} to {Limits.IsoMax}.";
    public const string ShutterInvalid = "Shutter speed must look like 1/60s or 2s.";
    public const string FocalLengthInvalid = "Focal length must look like 35 or 35mm.";

    // Hearts
    public const string HeartsNegative = "Hearts can't be below zero.";

    // Exhibits
    public const string ExhibitNameRequired = "Enter an exhibit name.";
    public static readonly string ExhibitNameTooLong = $"Exhibit names can be at most {Limits.ExhibitNameMax} characters.";
    public const string ExhibitNameTaken = "An exhibit with that name already exists.";
    public const string ExhibitNotFound = "That exhibit no longer exists.";

    // Themes
    public const string ThemeNameRequired = "Enter a theme name.";
    public static readonly string ThemeNameTooLong = $"Theme names can be at most {Limits.ThemeNameMax} characters.";
    public const string ThemeNameTaken = "A theme with that name already exists.";
    public const string AccentColorInvalid = "Accent color must be a hex color like #2F80D9.";
    public const string ThemeNotFound = "That theme doesn't exist.";
    public const string BuiltInThemeCannotBeDeleted = "Built-in themes can't be deleted.";

    // Service-level
    public const string HeartsTurnedOff = "Hearts are turned off for this exhibit.";
    public const string ExhibitUnavailable = "This exhibit isn't available right now.";
    public const string PhotoUnavailable = "This photo isn't available right now.";
    public const string PhotoNotInGallery = "That photo is no longer in the gallery.";
    public const string PinNotSetUp = "Set up a PIN before switching to Exhibit mode.";
    public const string NoPhotosChosen = "Choose at least one photo to add.";
    public const string CropRegionInvalid = "Choose the part of the photo to use.";
    public const string NothingToShowcase = "There is nothing to show yet. Add photos to an exhibit first.";
    public const string UiScaleInvalid = "UI scale must be 90%, 100%, 115% or 130%.";

    // Profile
    public const string ProfileNameRequired = "Enter your name.";
    public static readonly string ProfileNameTooLong = $"Names can be at most {Limits.ProfileNameMax} characters.";
    public static readonly string BioTooLong = $"The bio can be at most {Limits.BioMax} characters.";
    public static readonly string TooManySpecialties = $"Add at most {Limits.SpecialtiesMax} specialties.";
    public static readonly string SpecialtyTooLong = $"Each specialty can be at most {Limits.SpecialtyMax} characters.";
    public const string EmailInvalid = "Enter an email address like name@example.com.";
    public const string SocialLinkInvalid = "Enter a valid web address for your social media link, like instagram.com/yourname.";
    public const string WebsiteInvalid = "Enter a real web address for your website, like yourname.com or yourname.photo.";

    public static readonly string SocialLinkUnknownSite =
        $"Use a link to your profile on {SocialSites.NameList}. Put any other site in Website.";

    /// <summary>A link to the right site, but to a post or the home page instead of a profile.</summary>
    public static string SocialLinkNotProfile(string site, string example) =>
        $"That's a {site} link, but not to a profile. Use your profile link, like {example}.";
}

/// <summary>Length and range limits from the checklist (section 3.2).</summary>
public static class Limits
{
    public const int TitleMax = 120;
    public const int CaptionMax = 300;
    public const int StoryMax = 2000;
    public const int TagMax = 20;
    public const int IsoMin = 1;
    public const int IsoMax = 102400;
    public const int ExhibitNameMax = 60;
    public const int ThemeNameMax = 30;
    public const int ProfileNameMax = 60;
    public const int BioMax = 300;
    public const int SpecialtiesMax = 5;
    public const int SpecialtyMax = 30;
    public const int DominantColorsMax = 4;
    public const int TopTagsMax = 3;
}
