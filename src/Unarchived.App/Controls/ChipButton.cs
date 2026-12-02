using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>
/// A selectable chip (theme chips, "+ New theme", "+ tag", removable tag chips). Uses Button
/// underneath for keyboard and accessibility.
/// </summary>
public class ChipButton : Button, IThemedControl, Theming.IAutoFit
{
    private bool _selected;
    private Animated? _hoverFade;

    private Animated HoverFade => _hoverFade ??= new Animated(this);

    public ChipButton(string text)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Text = text;
        Font = Fonts.Small;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 8, 8);
        FitToText();
    }

    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            AccessibleDescription = value ? "Selected" : null;
            Invalidate();
        }
    }

    /// <summary>Draws a dashed outline, for "+ New theme" and "+ tag".</summary>
    public bool Dashed { get; set; }

    /// <summary>A color dot drawn before the text (theme accent).</summary>
    public Color? Dot { get; set; }

    /// <summary>The color for the selected outline and fill tint; defaults to the palette accent.</summary>
    public Color? AccentOverride { get; set; }

    public void Refit() => FitToText();

    public void FitToText()
    {
        Size text = TextRenderer.MeasureText(Text, Font);
        int dot = Dot is null ? 0 : Drawing.Scale(this, 14);
        Size = new Size(text.Width + Drawing.Scale(this, 22) + dot, text.Height + Drawing.Scale(this, 12));
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    protected override void OnMouseEnter(EventArgs e)
    {
        HoverFade.To(1f, Motion.Fast);
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        HoverFade.To(0f, Motion.Fast);
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        Color behind = Drawing.BackgroundBehind(this);
        g.Clear(behind);
        Drawing.Smooth(g);

        Color accent = AccentOverride ?? p.Accent;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color fill = _selected ? Palette.Mix(behind, accent, p.IsDark ? 0.3 : 0.16) : Palette.Mix(behind, p.SurfaceAlt, HoverFade.Value);
        Color border = _selected ? accent : p.Border;
        using (var path = Drawing.RoundedRect(r, r.Height / 2))
        {
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            using var pen = new Pen(border, 1f);
            if (Dashed)
                pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
            g.DrawPath(pen, path);
        }

        if (Focused && ShowFocusCues)
        {
            using var path = Drawing.RoundedRect(RectangleF.Inflate(r, -2, -2), (r.Height - 4) / 2);
            using var pen = new Pen(p.Accent, 1.5f);
            g.DrawPath(pen, path);
        }

        Rectangle textRect = ClientRectangle;
        if (Dot is Color dot)
        {
            int size = Drawing.Scale(this, 9);
            int x = Drawing.Scale(this, 11);
            using var brush = new SolidBrush(dot);
            g.FillEllipse(brush, x, (Height - size) / 2f, size, size);
            textRect = new Rectangle(x + size, 0, Width - x - size, Height);
        }
        Color text = !Enabled ? p.MutedText : _selected ? (p.IsDark ? p.SelectionText : Palette.Mix(accent, Color.Black, 0.3)) : p.Text;
        Drawing.CenterText(g, Text, Font, text, textRect);
    }
}
