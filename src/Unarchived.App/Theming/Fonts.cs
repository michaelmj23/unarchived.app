namespace Unarchived.App.Theming;

/// <summary>The app's fonts, created once and shared.</summary>
public static class Fonts
{
    private const string Family = "Segoe UI";
    private const string SemiboldFamily = "Segoe UI Semibold";

    public static Font Body { get; } = new(Family, 9.75f);
    public static Font Small { get; } = new(Family, 8.25f);
    public static Font SmallBold { get; } = new(SemiboldFamily, 8.25f);
    public static Font Label { get; } = new(SemiboldFamily, 9.75f);
    public static Font Section { get; } = new(SemiboldFamily, 11.25f);
    public static Font Title { get; } = new(SemiboldFamily, 15.75f);
    public static Font Display { get; } = new(SemiboldFamily, 21.75f);
    public static Font PinEntry { get; } = new(Family, 18f);
}
