namespace Unarchived.App.Theming;

/// <summary>
/// Every app color, for light and dark mode. This is the one place colors are defined;
/// screens ask <see cref="ThemeManager.Current"/> instead of hard-coding them.
/// </summary>
public sealed record Palette(
    bool IsDark,
    Color Background,
    Color Sidebar,
    Color Surface,
    Color SurfaceAlt,
    Color Input,
    Color Border,
    Color Text,
    Color MutedText,
    Color Accent,
    Color Selection,
    Color SelectionText,
    Color PrimaryButton,
    Color PrimaryButtonText,
    Color Danger,
    Color ToggleOff,
    Color Knob)
{
    public static Palette Light { get; } = new(
        IsDark: false,
        Background: Hex("#FFFFFF"),
        Sidebar: Hex("#F5F3EE"),
        Surface: Hex("#FFFFFF"),
        SurfaceAlt: Hex("#EFECE6"),
        Input: Hex("#FFFFFF"),
        Border: Hex("#D9D5CC"),
        Text: Hex("#2B2B2B"),
        MutedText: Hex("#76736C"),
        Accent: Hex("#2F80D9"),
        Selection: Hex("#DCEAF8"),
        SelectionText: Hex("#1F4E8C"),
        PrimaryButton: Hex("#2B2B2B"),
        PrimaryButtonText: Hex("#FFFFFF"),
        Danger: Hex("#C93C3C"),
        ToggleOff: Hex("#D6D2C9"),
        Knob: Hex("#FFFFFF"));

    public static Palette Dark { get; } = new(
        IsDark: true,
        Background: Hex("#1E1F22"),
        Sidebar: Hex("#25262A"),
        Surface: Hex("#2A2B2F"),
        SurfaceAlt: Hex("#303136"),
        Input: Hex("#2A2B2F"),
        Border: Hex("#44454B"),
        Text: Hex("#ECECEC"),
        MutedText: Hex("#A2A2A8"),
        Accent: Hex("#4A90E2"),
        Selection: Hex("#23395A"),
        SelectionText: Hex("#CFE3FF"),
        PrimaryButton: Hex("#ECECEC"),
        PrimaryButtonText: Hex("#1E1F22"),
        Danger: Hex("#EB7070"),
        ToggleOff: Hex("#4A4B52"),
        Knob: Hex("#FFFFFF"));

    public static Color Hex(string hex) => ColorTranslator.FromHtml(hex);

    /// <summary>Blends two colors; amount 0 gives <paramref name="a"/>, 1 gives <paramref name="b"/>.</summary>
    public static Color Mix(Color a, Color b, double amount) => Color.FromArgb(
        (int)Math.Round(a.R + (b.R - a.R) * amount),
        (int)Math.Round(a.G + (b.G - a.G) * amount),
        (int)Math.Round(a.B + (b.B - a.B) * amount));
}
