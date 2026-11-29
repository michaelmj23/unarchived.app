namespace Unarchived.Core.Rules;

/// <summary>Validation for photo files and photo text fields (checklist 3.2).</summary>
public static class PhotoRules
{
    private static readonly string[] SupportedExtensions = [".jpg", ".jpeg", ".png"];

    /// <summary>
    /// Checks a file chosen for import, relink or replace: not blank, and a JPG or PNG.
    /// Returns the trimmed path.
    /// </summary>
    public static string ValidateImportPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidPhotoException(RuleMessages.EmptyPhotoPath, Fields.FilePath);

        string trimmed = path.Trim();
        if (!IsSupportedImage(trimmed))
            throw new InvalidPhotoException(RuleMessages.UnsupportedImage, Fields.FilePath);

        return trimmed;
    }

    /// <summary>True for .jpg, .jpeg and .png (any letter case).</summary>
    public static bool IsSupportedImage(string path) =>
        SupportedExtensions.Contains(GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The file name without its folder, splitting on both \ and / so Windows paths work on any system.
    /// </summary>
    public static string GetFileName(string path)
    {
        int cut = path.LastIndexOfAny(['\\', '/']);
        return cut >= 0 ? path[(cut + 1)..] : path;
    }

    /// <summary>The extension including the dot (".jpg"), or "" when there is none.</summary>
    public static string GetExtension(string path)
    {
        string name = GetFileName(path);
        int dot = name.LastIndexOf('.');
        return dot >= 0 ? name[dot..] : "";
    }

    /// <summary>The file name without folder or extension.</summary>
    public static string GetFileNameWithoutExtension(string path)
    {
        string name = GetFileName(path);
        int dot = name.LastIndexOf('.');
        return dot >= 0 ? name[..dot] : name;
    }

    /// <summary>
    /// The title used at import: the typed title if not blank, else the file name without extension,
    /// else "Untitled photo". A file-name title is cut to 120 characters; a typed one must fit.
    /// </summary>
    public static string ImportTitle(string? typedTitle, string? filePath)
    {
        if (!string.IsNullOrWhiteSpace(typedTitle))
            return ValidateTitle(typedTitle);

        string fromFile = GetFileNameWithoutExtension(filePath ?? "").Trim();
        if (fromFile.Length == 0)
            return RuleMessages.UntitledPhoto;

        return fromFile.Length > Limits.TitleMax ? fromFile[..Limits.TitleMax].TrimEnd() : fromFile;
    }

    /// <summary>Title when edited: required, at most 120 characters. Returns it trimmed.</summary>
    public static string ValidateTitle(string? title)
    {
        string trimmed = (title ?? "").Trim();
        if (trimmed.Length == 0)
            throw new InvalidPhotoException(RuleMessages.TitleRequired, Fields.Title);
        if (trimmed.Length > Limits.TitleMax)
            throw new InvalidPhotoException(RuleMessages.TitleTooLong, Fields.Title);
        return trimmed;
    }

    /// <summary>Optional caption, at most 300 characters. Returns it trimmed ("" when blank).</summary>
    public static string ValidateCaption(string? caption)
    {
        string trimmed = (caption ?? "").Trim();
        if (trimmed.Length > Limits.CaptionMax)
            throw new InvalidPhotoException(RuleMessages.CaptionTooLong, Fields.Caption);
        return trimmed;
    }

    /// <summary>Optional story, at most 2000 characters. Returns it trimmed ("" when blank).</summary>
    public static string ValidateStory(string? story)
    {
        string trimmed = (story ?? "").Trim();
        if (trimmed.Length > Limits.StoryMax)
            throw new InvalidPhotoException(RuleMessages.StoryTooLong, Fields.Story);
        return trimmed;
    }

    /// <summary>Rotation must be 0, 90, 180 or 270.</summary>
    public static int ValidateRotation(int degrees)
    {
        if (degrees is not (0 or 90 or 180 or 270))
            throw new InvalidPhotoException(RuleMessages.RotationInvalid, Fields.Rotation);
        return degrees;
    }

    /// <summary>Up to 4 hex colors like #2F80D9. Returns them upper-cased.</summary>
    public static IReadOnlyList<string> ValidateDominantColors(IEnumerable<string>? colors)
    {
        var list = (colors ?? []).ToList();
        if (list.Count > Limits.DominantColorsMax || !list.All(ColorRules.IsHexColor))
            throw new InvalidPhotoException(RuleMessages.DominantColorsInvalid, Fields.DominantColors);
        return list.Select(ColorRules.Normalize).ToList();
    }
}
