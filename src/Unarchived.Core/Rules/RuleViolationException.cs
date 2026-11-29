namespace Unarchived.Core.Rules;

/// <summary>
/// A broken rule whose <see cref="Exception.Message"/> is written for the user and can be shown as-is.
/// <see cref="Field"/> names the input the message belongs to, so screens can show it next to that field.
/// </summary>
public class RuleViolationException : Exception
{
    public RuleViolationException(string message, string? field = null)
        : base(message)
    {
        Field = field;
    }

    /// <summary>The field the message belongs to (see <see cref="Fields"/>), or null for a general message.</summary>
    public string? Field { get; }
}

/// <summary>A broken rule about a photo: its file, type, title, tags, camera settings or rotation.</summary>
public class InvalidPhotoException : RuleViolationException
{
    public InvalidPhotoException(string message, string? field = null)
        : base(message, field)
    {
    }
}

/// <summary>Field names carried by <see cref="RuleViolationException.Field"/>.</summary>
public static class Fields
{
    public const string FilePath = "FilePath";
    public const string PhotoType = "PhotoType";
    public const string Title = "Title";
    public const string Caption = "Caption";
    public const string Story = "Story";
    public const string Tags = "Tags";
    public const string Aperture = "Aperture";
    public const string Iso = "Iso";
    public const string Shutter = "Shutter";
    public const string FocalLength = "FocalLength";
    public const string Rotation = "Rotation";
    public const string DominantColors = "DominantColors";
    public const string ExhibitName = "ExhibitName";
    public const string ThemeName = "ThemeName";
    public const string AccentColor = "AccentColor";
    public const string Position = "Position";
    public const string Hearts = "Hearts";
    public const string ProfileName = "ProfileName";
    public const string Bio = "Bio";
    public const string Specialties = "Specialties";
    public const string Email = "Email";
    public const string SocialLink = "SocialLink";
    public const string Website = "Website";
}
