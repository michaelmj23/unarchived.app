using Unarchived.Core.Rules;

namespace Unarchived.Core.Models;

/// <summary>The three photo types. Chosen at import and fixed afterwards.</summary>
public enum PhotoType
{
    Landscape,
    Portrait,
    Street,
}

/// <summary>
/// A photo in an exhibit. Abstract: every photo is a <see cref="LandscapePhoto"/>,
/// <see cref="PortraitPhoto"/> or <see cref="StreetPhoto"/>, and each type presents its
/// camera details differently. Every setter validates, so a photo can't hold bad data.
/// </summary>
public abstract class Photo : IPresentable
{
    private string _title;
    private string _caption = "";
    private string _story = "";
    private IReadOnlyList<string> _tags = [];
    private IReadOnlyList<string> _dominantColors = [];
    private int _rotation;

    protected Photo(string filePath, string contentHash, string title, FavoriteCounter? hearts, Guid? id)
    {
        Id = id ?? Guid.NewGuid();
        (FilePath, ContentHash) = ValidateFile(filePath, contentHash);
        _title = PhotoRules.ValidateTitle(title);
        Hearts = hearts ?? new FavoriteCounter();
    }

    public Guid Id { get; }

    /// <summary>The type, fixed for the life of the photo.</summary>
    public abstract PhotoType Type { get; }

    /// <summary>"Landscape", "Portrait" or "Street": the chip on the image.</summary>
    public string TypeLabel => Type.ToString();

    /// <summary>"Landscape photo" and so on: the Type line in Most loved.</summary>
    public string TypeDescription => $"{TypeLabel} photo";

    /// <summary>Path of the copy in AppData\Local\Unarchived\Photos.</summary>
    public string FilePath { get; private set; }

    /// <summary>SHA-256 of the file bytes (lowercase hex). Two photos are "the same" when this matches.</summary>
    public string ContentHash { get; private set; }

    public string Title
    {
        get => _title;
        internal set => _title = PhotoRules.ValidateTitle(value);
    }

    public string Caption
    {
        get => _caption;
        internal set => _caption = PhotoRules.ValidateCaption(value);
    }

    public string Story
    {
        get => _story;
        internal set => _story = PhotoRules.ValidateStory(value);
    }

    public IReadOnlyList<string> Tags => _tags;

    public CameraSettings Camera { get; internal set; } = CameraSettings.Empty;

    public IReadOnlyList<string> DominantColors
    {
        get => _dominantColors;
        internal set => _dominantColors = PhotoRules.ValidateDominantColors(value);
    }

    public FavoriteCounter Hearts { get; }

    public int Rotation
    {
        get => _rotation;
        internal set => _rotation = PhotoRules.ValidateRotation(value);
    }

    /// <summary>Turns the photo a further 90 degrees clockwise (270 wraps to 0). The file is never changed.</summary>
    internal void Rotate() => Rotation = (Rotation + 90) % 360;

    /// <summary>Replaces all tags with the normalized list.</summary>
    internal void SetTags(IEnumerable<string?> tags) => _tags = TagRules.NormalizeAll(tags);

    /// <summary>Adds one tag (normalized). Adding a tag that is already there does nothing.</summary>
    internal void AddTag(string? tag) => SetTags(_tags.Append(tag));

    /// <summary>Removes one tag, matched after normalizing.</summary>
    internal void RemoveTag(string? tag)
    {
        string? normalized = TagRules.Normalize(tag);
        _tags = _tags.Where(t => t != normalized).ToList();
    }

    /// <summary>
    /// Points the photo at a new copy (relink or replace). Title, tags, hearts and other details are kept.
    /// Duplicate checks against the rest of the exhibit happen in <see cref="Exhibit.ReplacePhotoFile"/>.
    /// </summary>
    internal void SetFile(string filePath, string contentHash) =>
        (FilePath, ContentHash) = ValidateFile(filePath, contentHash);

    public abstract string GetCaptionText();

    private static (string Path, string Hash) ValidateFile(string filePath, string contentHash)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new InvalidPhotoException(RuleMessages.EmptyPhotoPath, Fields.FilePath);
        if (string.IsNullOrWhiteSpace(contentHash))
            throw new ArgumentException("A photo needs the SHA-256 hash of its file.", nameof(contentHash));
        return (filePath.Trim(), contentHash.Trim().ToLowerInvariant());
    }
}

/// <summary>A landscape: the full exposure triangle matters, so all settings are listed.</summary>
public sealed class LandscapePhoto : Photo
{
    public LandscapePhoto(string filePath, string contentHash, string title, FavoriteCounter? hearts = null, Guid? id = null)
        : base(filePath, contentHash, title, hearts, id)
    {
    }

    public override PhotoType Type => PhotoType.Landscape;

    public override string GetCaptionText() =>
        Camera.Summary(Camera.Aperture, Camera.IsoText, Camera.ShutterSpeed, Camera.FocalLength);
}

/// <summary>A portrait: lens and aperture (depth of field) lead.</summary>
public sealed class PortraitPhoto : Photo
{
    public PortraitPhoto(string filePath, string contentHash, string title, FavoriteCounter? hearts = null, Guid? id = null)
        : base(filePath, contentHash, title, hearts, id)
    {
    }

    public override PhotoType Type => PhotoType.Portrait;

    public override string GetCaptionText() =>
        Camera.Summary(Camera.FocalLength, Camera.Aperture, Camera.ShutterSpeed, Camera.IsoText);
}

/// <summary>A street photo: shutter speed and ISO (catching the moment in available light) lead.</summary>
public sealed class StreetPhoto : Photo
{
    public StreetPhoto(string filePath, string contentHash, string title, FavoriteCounter? hearts = null, Guid? id = null)
        : base(filePath, contentHash, title, hearts, id)
    {
    }

    public override PhotoType Type => PhotoType.Street;

    public override string GetCaptionText() =>
        Camera.Summary(Camera.ShutterSpeed, Camera.IsoText, Camera.Aperture, Camera.FocalLength);
}

/// <summary>Creates the right <see cref="Photo"/> subclass for a <see cref="PhotoType"/>.</summary>
public static class PhotoFactory
{
    public static Photo Create(PhotoType type, string filePath, string contentHash, string title,
        FavoriteCounter? hearts = null, Guid? id = null) => type switch
    {
        PhotoType.Landscape => new LandscapePhoto(filePath, contentHash, title, hearts, id),
        PhotoType.Portrait => new PortraitPhoto(filePath, contentHash, title, hearts, id),
        PhotoType.Street => new StreetPhoto(filePath, contentHash, title, hearts, id),
        _ => throw new InvalidPhotoException(RuleMessages.PhotoTypeRequired, Fields.PhotoType),
    };

    /// <summary>Parses "Landscape", "LandscapePhoto" and so on (any case). Throws for anything else.</summary>
    public static PhotoType ParseType(string? name)
    {
        string n = (name ?? "").Trim();
        if (n.EndsWith("Photo", StringComparison.OrdinalIgnoreCase))
            n = n[..^"Photo".Length];
        if (Enum.TryParse(n, ignoreCase: true, out PhotoType type) && Enum.IsDefined(type)
            && !int.TryParse(n, out _))
        {
            return type;
        }
        throw new InvalidPhotoException(RuleMessages.PhotoTypeRequired, Fields.PhotoType);
    }
}
