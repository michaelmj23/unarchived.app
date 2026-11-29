namespace Unarchived.Core.Rules;

/// <summary>Exhibit and theme name checks (checklist 3.2). Uniqueness is checked by <c>Gallery</c>.</summary>
public static class NameRules
{
    /// <summary>Exhibit names: required, at most 60 characters. Returns the name trimmed.</summary>
    public static string ValidateExhibitName(string? name)
    {
        string trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            throw new RuleViolationException(RuleMessages.ExhibitNameRequired, Fields.ExhibitName);
        if (trimmed.Length > Limits.ExhibitNameMax)
            throw new RuleViolationException(RuleMessages.ExhibitNameTooLong, Fields.ExhibitName);
        return trimmed;
    }

    /// <summary>Theme names: required, at most 30 characters. Returns the name trimmed.</summary>
    public static string ValidateThemeName(string? name)
    {
        string trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            throw new RuleViolationException(RuleMessages.ThemeNameRequired, Fields.ThemeName);
        if (trimmed.Length > Limits.ThemeNameMax)
            throw new RuleViolationException(RuleMessages.ThemeNameTooLong, Fields.ThemeName);
        return trimmed;
    }

    /// <summary>Accent colors must be a hex color like #2F80D9. Returns it upper-cased.</summary>
    public static string ValidateAccentColor(string? color)
    {
        if (!ColorRules.IsHexColor(color))
            throw new RuleViolationException(RuleMessages.AccentColorInvalid, Fields.AccentColor);
        return ColorRules.Normalize(color!);
    }

    /// <summary>Case-insensitive name comparison used for exhibit and theme uniqueness.</summary>
    public static bool SameName(string? a, string? b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
