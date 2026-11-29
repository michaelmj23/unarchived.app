using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>A card: rounded corners, surface fill and a thin border. Children sit inside its padding.</summary>
public class RoundedPanel : Panel, IThemedControl
{
    public RoundedPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Padding = new Padding(20);
    }

    public int Radius { get; set; } = 14;

    /// <summary>Fill with the alternate surface (search boxes, stat tiles) instead of the card surface.</summary>
    public bool UseAltSurface { get; set; }

    /// <summary>When set, used instead of the palette surface (for theme-colored panels in the Showcase).</summary>
    public Color? FillOverride { get; set; }

    public bool ShowBorder { get; set; } = true;

    public void ApplyTheme(Palette palette)
    {
        BackColor = FillOverride ?? (UseAltSurface ? palette.SurfaceAlt : palette.Surface);
        ForeColor = palette.Text;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Drawing.FillPill(g, r, BackColor, ShowBorder ? p.Border : null, Drawing.Scale(this, Radius));
    }
}
