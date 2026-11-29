using System.Text.RegularExpressions;

namespace Unarchived.Core.Rules;

/// <summary>Hex color checks shared by themes and dominant colors.</summary>
public static partial class ColorRules
{
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();

    /// <summary>True for a 6-digit hex color with a leading # (like #2F80D9).</summary>
    public static bool IsHexColor(string? value) => value is not null && HexColor().IsMatch(value.Trim());

    /// <summary>Trims and upper-cases a hex color. Call only after <see cref="IsHexColor"/>.</summary>
    public static string Normalize(string value) => value.Trim().ToUpperInvariant();
}
