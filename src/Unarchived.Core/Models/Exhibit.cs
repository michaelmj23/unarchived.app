using Unarchived.Core.Rules;

namespace Unarchived.Core.Models;

/// <summary>
/// A themed, ordered collection of photos. Name uniqueness and theme existence are checked by
/// <see cref="Gallery"/>, which owns all exhibits.
/// </summary>
public sealed class Exhibit
{
    private readonly List<Photo> _photos = [];
    private string _name;

    internal Exhibit(string name, string? themeName, Guid? id = null)
    {
        Id = id ?? Guid.NewGuid();
        _name = NameRules.ValidateExhibitName(name);
        ThemeName = string.IsNullOrWhiteSpace(themeName) ? null : themeName.Trim();
    }

    public Guid Id { get; }

    public string Name
    {
        get => _name;
        internal set => _name = NameRules.ValidateExhibitName(value);
    }

    /// <summary>
    /// The saved theme name, kept exactly as saved even when that theme no longer exists.
    /// Null means "No theme". Use <see cref="Gallery.ResolveTheme"/> to get the theme to display.
    /// </summary>
    public string? ThemeName { get; internal set; }

    public bool ShowCaptions { get; internal set; } = true;

    public bool AmbientBackdrop { get; internal set; } = true;

    public bool VisitorFavorites { get; internal set; } = true;

    /// <summary>All photos in order, including ones whose file is missing.</summary>
    public IReadOnlyList<Photo> Photos => _photos;

    /// <summary>Total hearts over every photo, missing ones included (Owner-mode view).</summary>
    public int TotalHearts => PhotoStats.TotalHearts(_photos);

    /// <summary>Up to 3 most common tags over every photo (Owner-mode view).</summary>
    public IReadOnlyList<string> TopTags => PhotoStats.TopTags(_photos);

    /// <summary>True when a photo with the same content (SHA-256) is already here, ignoring <paramref name="except"/>.</summary>
    public bool ContainsContent(string contentHash, Photo? except = null) =>
        _photos.Any(p => p != except && string.Equals(p.ContentHash, contentHash, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds a photo at the end. The same content twice in one exhibit is rejected.</summary>
    internal void AddPhoto(Photo photo)
    {
        ArgumentNullException.ThrowIfNull(photo);
        if (ContainsContent(photo.ContentHash))
            throw new InvalidPhotoException(RuleMessages.DuplicatePhotoInExhibit, Fields.FilePath);
        _photos.Add(photo);
    }

    /// <summary>
    /// Adds a photo while loading a save file. A duplicate is skipped (not an error) and false is returned.
    /// </summary>
    internal bool TryAddLoadedPhoto(Photo photo)
    {
        if (ContainsContent(photo.ContentHash))
            return false;
        _photos.Add(photo);
        return true;
    }

    /// <summary>Removes a photo from this exhibit only. Deleting its copy is a separate, asked-for step.</summary>
    internal void RemovePhoto(Photo photo)
    {
        if (!_photos.Remove(photo))
            throw new RuleViolationException(RuleMessages.PhotoNotInExhibit);
    }

    /// <summary>Moves the photo at <paramref name="from"/> to <paramref name="to"/>. Both positions must exist.</summary>
    internal void MovePhoto(int from, int to)
    {
        if (from < 0 || from >= _photos.Count || to < 0 || to >= _photos.Count)
            throw new RuleViolationException(RuleMessages.PositionOutOfRange, Fields.Position);
        if (from == to)
            return;

        Photo photo = _photos[from];
        _photos.RemoveAt(from);
        _photos.Insert(to, photo);
    }

    /// <summary>
    /// Points a photo at a new copy (relink or replace), keeping its details and hearts.
    /// The new content can't match another photo in this exhibit.
    /// </summary>
    internal void ReplacePhotoFile(Photo photo, string newFilePath, string newContentHash)
    {
        if (!_photos.Contains(photo))
            throw new RuleViolationException(RuleMessages.PhotoNotInExhibit);
        if (ContainsContent(newContentHash, except: photo))
            throw new InvalidPhotoException(RuleMessages.DuplicatePhotoInExhibit, Fields.FilePath);
        photo.SetFile(newFilePath, newContentHash);
    }

    /// <summary>Photos whose file still exists, in order. Only these appear in Showcase and Most loved.</summary>
    public IReadOnlyList<Photo> GetShowablePhotos(IFileProbe probe) =>
        _photos.Where(p => probe.Exists(p.FilePath)).ToList();

    /// <summary>Photos whose file is gone ("File not found"), in order.</summary>
    public IReadOnlyList<Photo> GetMissingPhotos(IFileProbe probe) =>
        _photos.Where(p => !probe.Exists(p.FilePath)).ToList();

    /// <summary>
    /// True when more than half the photos are missing (missing × 2 &gt; total). An empty exhibit
    /// is never hidden. Only Exhibit mode hides exhibits; the gallery service applies that.
    /// </summary>
    public bool IsHiddenFromVisitors(IFileProbe probe)
    {
        int missing = GetMissingPhotos(probe).Count;
        return missing * 2 > _photos.Count;
    }

    public override string ToString() => Name;
}
