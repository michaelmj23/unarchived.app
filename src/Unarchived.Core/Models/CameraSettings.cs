using System.Globalization;
using System.Text.RegularExpressions;
using Unarchived.Core.Rules;

namespace Unarchived.Core.Models;

/// <summary>
/// Camera settings typed in by the owner. Blank means unknown. The app never reads EXIF data,
/// so there is no "source" field. Instances are immutable; create them with <see cref="Parse"/>.
/// </summary>
public sealed partial class CameraSettings
{
    [GeneratedRegex(@"^[fF]/\d+(\.\d+)?$")]
    private static partial Regex ApertureShape();

    [GeneratedRegex(@"^\d+$")]
    private static partial Regex WholeNumber();

    [GeneratedRegex(@"^(\d+/\d+|\d+(\.\d+)?)[sS]?$")]
    private static partial Regex ShutterShape();

    [GeneratedRegex(@"^\d+(\.\d+)?([mM][mM])?$")]
    private static partial Regex FocalShape();

    /// <summary>No camera settings known.</summary>
    public static CameraSettings Empty { get; } = new("", null, "", "");

    private CameraSettings(string aperture, int? iso, string shutterSpeed, string focalLength)
    {
        Aperture = aperture;
        Iso = iso;
        ShutterSpeed = shutterSpeed;
        FocalLength = focalLength;
    }

    /// <summary>Like "f/1.8", or "" when unknown.</summary>
    public string Aperture { get; }

    /// <summary>1 to 102400, or null when unknown.</summary>
    public int? Iso { get; }

    /// <summary>Like "1/60s" or "2s", or "" when unknown.</summary>
    public string ShutterSpeed { get; }

    /// <summary>Like "35mm", or "" when unknown.</summary>
    public string FocalLength { get; }

    public bool IsEmpty => Aperture.Length == 0 && Iso is null && ShutterSpeed.Length == 0 && FocalLength.Length == 0;

    /// <summary>
    /// Validates the four typed fields. Blank fields are allowed. Throws
    /// <see cref="InvalidPhotoException"/> naming the first bad field.
    /// Values are tidied: "F/1.8" becomes "f/1.8", "1/60" becomes "1/60s", "35" becomes "35mm".
    /// </summary>
    public static CameraSettings Parse(string? aperture, string? iso, string? shutterSpeed, string? focalLength) =>
        new(ParseAperture(aperture), ParseIso(iso), ParseShutter(shutterSpeed), ParseFocalLength(focalLength));

    public static string ParseAperture(string? value)
    {
        string v = (value ?? "").Trim();
        if (v.Length == 0)
            return "";
        if (!ApertureShape().IsMatch(v))
            throw new InvalidPhotoException(RuleMessages.ApertureInvalid, Fields.Aperture);
        return "f/" + v[2..];
    }

    public static int? ParseIso(string? value)
    {
        string v = (value ?? "").Trim();
        if (v.Length == 0)
            return null;
        if (!WholeNumber().IsMatch(v)
            || !int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int iso)
            || iso < Limits.IsoMin || iso > Limits.IsoMax)
        {
            throw new InvalidPhotoException(RuleMessages.IsoInvalid, Fields.Iso);
        }
        return iso;
    }

    public static string ParseShutter(string? value)
    {
        string v = (value ?? "").Trim();
        if (v.Length == 0)
            return "";
        if (!ShutterShape().IsMatch(v))
            throw new InvalidPhotoException(RuleMessages.ShutterInvalid, Fields.Shutter);
        return v.TrimEnd('s', 'S') + "s";
    }

    public static string ParseFocalLength(string? value)
    {
        string v = (value ?? "").Trim();
        if (v.Length == 0)
            return "";
        if (!FocalShape().IsMatch(v))
            throw new InvalidPhotoException(RuleMessages.FocalLengthInvalid, Fields.FocalLength);
        string number = v.EndsWith("mm", StringComparison.OrdinalIgnoreCase) ? v[..^2] : v;
        return number + "mm";
    }

    /// <summary>ISO as display text ("ISO 800"), or "" when unknown.</summary>
    public string IsoText => Iso is int i ? $"ISO {i.ToString(CultureInfo.InvariantCulture)}" : "";

    /// <summary>
    /// Joins the known values in the given order with " | ", for example "f/1.8 | ISO 800 | 1/60s".
    /// </summary>
    public string Summary(params string[] parts) =>
        string.Join(" | ", parts.Where(p => p.Length > 0));

    /// <summary>All known values in the standard order: aperture, ISO, shutter, focal length.</summary>
    public string Summary() => Summary(Aperture, IsoText, ShutterSpeed, FocalLength);
}
