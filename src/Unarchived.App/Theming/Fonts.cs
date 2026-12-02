namespace Unarchived.App.Theming;

/// <summary>
/// The app's fonts, sized for the current UI scale (Settings → Appearance). They are rebuilt when
/// the scale changes; windows created afterwards pick up the new sizes.
/// </summary>
public static class Fonts
{
    private const string Family = "Segoe UI";
    private const string SemiboldFamily = "Segoe UI Semibold";

    static Fonts() => Build();

    public static Font Body { get; private set; } = null!;
    public static Font Small { get; private set; } = null!;
    public static Font SmallBold { get; private set; } = null!;
    public static Font Label { get; private set; } = null!;
    public static Font Section { get; private set; } = null!;
    public static Font Title { get; private set; } = null!;
    public static Font Display { get; private set; } = null!;
    public static Font PinEntry { get; private set; } = null!;

    /// <summary>Recreates every font at the current <see cref="UiScale.Factor"/>.</summary>
    internal static void Build()
    {
        float f = UiScale.Factor;
        // Older fonts are not disposed: controls that already use them keep drawing until they close.
        Body = new Font(Family, 9.75f * f);
        Small = new Font(Family, 8.25f * f);
        SmallBold = new Font(SemiboldFamily, 8.25f * f);
        Label = new Font(SemiboldFamily, 9.75f * f);
        Section = new Font(SemiboldFamily, 11.25f * f);
        Title = new Font(SemiboldFamily, 15.75f * f);
        Display = new Font(SemiboldFamily, 21.75f * f);
        PinEntry = new Font(Family, 18f * f);
    }
}

/// <summary>
/// The UI scale chosen in Settings (90–130%). Fonts follow it, hand-drawn sizes go through
/// <see cref="Px"/>, and each window and page scales its laid-out controls once when it is built.
/// Windows display scaling (DPI) still applies on top, through WinForms' own scaling.
/// </summary>
public static class UiScale
{
    public static float Factor { get; private set; } = 1f;

    /// <summary>Sets the scale from a percentage and rebuilds the fonts. Returns true if it changed.</summary>
    public static bool Set(int percent)
    {
        float factor = Math.Clamp(percent, 50, 200) / 100f;
        if (Math.Abs(factor - Factor) < 0.001f)
            return false;
        Factor = factor;
        Fonts.Build();
        return true;
    }

    /// <summary>A design size (at 96 DPI and 100%) in device pixels for this control.</summary>
    public static int Px(Control control, int value) =>
        control.LogicalToDeviceUnits((int)Math.Round(value * Factor));

    /// <summary>
    /// Scales a control built with design sizes (bounds, margins, padding, table column widths) by
    /// the UI scale. Call once, after building it and before showing it.
    /// </summary>
    public static void Apply(Control control)
    {
        if (Math.Abs(Factor - 1f) < 0.001f)
            return;
        control.Scale(new SizeF(Factor, Factor));
        // Controls that size themselves to their (already scaled) text were just scaled a second
        // time; let them fit their text again.
        foreach (IAutoFit fit in Descendants(control).OfType<IAutoFit>())
            fit.Refit();
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control d in Descendants(child))
                yield return d;
        }
    }
}

/// <summary>A control that sizes itself to its text, and can do so again after scaling.</summary>
public interface IAutoFit
{
    void Refit();
}
