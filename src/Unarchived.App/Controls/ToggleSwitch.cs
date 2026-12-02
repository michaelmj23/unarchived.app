using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>
/// An on/off switch. It is a CheckBox underneath, so Space toggles it and screen readers announce it.
/// The <see cref="Control.Text"/> is used only as the accessible name; put the visible label beside it.
/// </summary>
public class ToggleSwitch : CheckBox, IThemedControl
{
    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Size = new Size(40, 22);
        Cursor = Cursors.Hand;
        Appearance = Appearance.Button;
    }

    /// <summary>The accent used when on (the exhibit theme, if set).</summary>
    public Color? AccentOverride { get; set; }

    private Animated? _knob;
    private bool _clicked;

    private Animated Knob => _knob ??= new Animated(this, Checked ? 1f : 0f);

    public void ApplyTheme(Palette palette) => Invalidate();

    protected override void OnClick(EventArgs e)
    {
        _clicked = true; // the Checked change that follows came from a person
        base.OnClick(e);
        _clicked = false;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        if (_clicked)
            Knob.To(Checked ? 1f : 0f, Motion.Fast);
        else
            Knob.Set(Checked ? 1f : 0f);
        base.OnCheckedChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);

        float h = Math.Min(Height - 2, Width / 1.8f);
        var track = new RectangleF(1, (Height - h) / 2, h * 1.8f, h);
        float on = Knob.Value;
        Color fill = Palette.Mix(p.ToggleOff, AccentOverride ?? p.Accent, on);
        if (!Enabled)
            fill = Palette.Mix(fill, p.Background, 0.55);
        Drawing.FillPill(g, track, fill);

        float knob = h - 6;
        float x = track.X + 3 + (track.Width - knob - 6) * on;
        using (var brush = new SolidBrush(p.Knob))
            g.FillEllipse(brush, x, track.Y + 3, knob, knob);

        if (Focused && ShowFocusCues)
        {
            using var path = Drawing.RoundedRect(RectangleF.Inflate(track, 1.5f, 1.5f), (h + 3) / 2);
            using var pen = new Pen(p.Accent, 1.5f);
            g.DrawPath(pen, path);
        }
    }
}
