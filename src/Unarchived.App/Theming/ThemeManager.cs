using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Unarchived.App.Theming;

/// <summary>How a control should be colored when the theme changes.</summary>
public enum ThemeRole
{
    /// <summary>Colored by its type (forms and pages get the background; labels inherit).</summary>
    Auto,
    Sidebar,
    Surface,
    SurfaceAlt,
    Muted,
    Heading,
    Error,
    Accent,

    /// <summary>A 1-pixel line in the border color.</summary>
    Divider,

    /// <summary>A highlighted notice, such as the Profile welcome message.</summary>
    Banner,
}

/// <summary>Custom-drawn controls repaint themselves from <see cref="ThemeManager.Current"/>.</summary>
public interface IThemedControl
{
    void ApplyTheme(Palette palette);
}

/// <summary>
/// Applies the light or dark palette to every open window, including dialogs, without a restart.
/// </summary>
public static class ThemeManager
{
    private static readonly ConditionalWeakTable<Control, StrongBox<ThemeRole>> Roles = new();

    public static Palette Current { get; private set; } = Palette.Dark;

    /// <summary>Raised after the palette changes and every open form has been recolored.</summary>
    public static event EventHandler? Changed;

    public static void SetDarkMode(bool dark)
    {
        Palette next = dark ? Palette.Dark : Palette.Light;
        if (ReferenceEquals(next, Current))
            return;
        Current = next;
        foreach (Form form in Application.OpenForms.Cast<Form>().ToList())
            Apply(form);
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Gives a control a color role. Returns the control for chaining.</summary>
    public static T WithRole<T>(this T control, ThemeRole role) where T : Control
    {
        Roles.AddOrUpdate(control, new StrongBox<ThemeRole>(role));
        Apply(control, recurse: false);
        return control;
    }

    /// <summary>Colors a control and (by default) all its children.</summary>
    public static void Apply(Control control, bool recurse = true)
    {
        Palette p = Current;
        ThemeRole role = Roles.TryGetValue(control, out var box) ? box.Value : ThemeRole.Auto;

        switch (role)
        {
            case ThemeRole.Sidebar:
                control.BackColor = p.Sidebar;
                control.ForeColor = p.Text;
                break;
            case ThemeRole.Surface:
                control.BackColor = p.Surface;
                control.ForeColor = p.Text;
                break;
            case ThemeRole.SurfaceAlt:
                control.BackColor = p.SurfaceAlt;
                control.ForeColor = p.Text;
                break;
            case ThemeRole.Muted:
                control.ForeColor = p.MutedText;
                break;
            case ThemeRole.Heading:
                control.ForeColor = p.Text;
                break;
            case ThemeRole.Error:
                control.ForeColor = p.Danger;
                break;
            case ThemeRole.Accent:
                control.ForeColor = p.Accent;
                break;
            case ThemeRole.Divider:
                control.BackColor = p.Border;
                break;
            case ThemeRole.Banner:
                control.BackColor = p.Selection;
                control.ForeColor = p.SelectionText;
                break;
            default:
                ApplyByType(control, p);
                break;
        }

        if (control is IThemedControl themed)
            themed.ApplyTheme(p);
        if (control is ScrollableControl { AutoScroll: true } or TextBoxBase { Multiline: true })
            UseDarkScrollbars(control, p.IsDark);
        if (control is Form form && form.IsHandleCreated)
            UseDarkTitleBar(form, p.IsDark);

        if (recurse)
        {
            foreach (Control child in control.Controls)
                Apply(child);
        }
        control.Invalidate();
    }

    private static void ApplyByType(Control control, Palette p)
    {
        switch (control)
        {
            case Form or UserControl:
                control.BackColor = p.Background;
                control.ForeColor = p.Text;
                break;
            case TextBoxBase box:
                box.BackColor = p.Input;
                box.ForeColor = p.Text;
                break;
            case LinkLabel link:
                link.LinkColor = p.Accent;
                link.ActiveLinkColor = p.Accent;
                link.VisitedLinkColor = p.Accent;
                link.DisabledLinkColor = p.MutedText;
                break;
            case ProgressBar bar:
                bar.ForeColor = p.Accent;
                break;
        }
    }

    // ---- Windows scrollbars ----

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    private static readonly ConditionalWeakTable<Control, object> ScrollbarHooked = new();

    /// <summary>Dark scrollbars in dark mode (Windows 10 1809 and later). Ignored elsewhere.</summary>
    private static void UseDarkScrollbars(Control control, bool dark)
    {
        if (!control.IsHandleCreated)
        {
            if (!ScrollbarHooked.TryGetValue(control, out _))
            {
                ScrollbarHooked.Add(control, new object());
                control.HandleCreated += (_, _) => UseDarkScrollbars(control, Current.IsDark);
            }
            return;
        }
        try
        {
            SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : "Explorer", null);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Not supported: keep the default scrollbars.
        }
    }

    // ---- Windows title bar ----

    private const int DwmUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Asks Windows 10/11 to draw the title bar dark. Ignored on older systems.</summary>
    public static void UseDarkTitleBar(Form form, bool dark)
    {
        try
        {
            int on = dark ? 1 : 0;
            DwmSetWindowAttribute(form.Handle, DwmUseImmersiveDarkMode, ref on, sizeof(int));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Not supported: keep the default title bar.
        }
    }
}
