using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;

namespace Unarchived.App.Showcase;

/// <summary>
/// Showcase colors (checklist section 1, option A). The exhibit theme's accent colors the progress
/// bar, buttons and selected items. Ambient backdrop on: the photo's dominant color tints the
/// background. Off: the theme sets the background. The Black fallback is black accent on black.
/// </summary>
public sealed class ShowcaseColors
{
    private readonly ExhibitTheme _theme;
    private readonly bool _ambient;

    public ShowcaseColors(ExhibitTheme theme, bool ambientBackdrop)
    {
        _theme = theme;
        _ambient = ambientBackdrop;
        Accent = Palette.Hex(theme.AccentColor);
    }

    public Color Accent { get; }

    /// <summary>The background behind the photos for the given photo.</summary>
    public Color BackgroundFor(Photo? photo)
    {
        Palette p = ThemeManager.Current;
        if (_ambient && photo is { DominantColors.Count: > 0 })
            return Palette.Mix(Palette.Hex(photo.DominantColors[0]), p.Background, p.IsDark ? 0.55 : 0.45);
        if (_theme.IsFallback)
            return Color.Black;
        return Palette.Mix(Accent, p.Background, p.IsDark ? 0.8 : 0.86);
    }

    public static Color TextOn(Color background) => PhotoPainter.ReadableText(background);

    public static Color MutedOn(Color background) => Palette.Mix(TextOn(background), background, 0.35);

    /// <summary>
    /// The accent, unless it would vanish against the background (the Black theme on a black
    /// backdrop): then the text color is used so the progress bar stays visible.
    /// </summary>
    public Color VisibleAccentOn(Color background) =>
        Math.Abs(Luminance(Accent) - Luminance(background)) < 0.18 ? TextOn(background) : Accent;

    private static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
}
