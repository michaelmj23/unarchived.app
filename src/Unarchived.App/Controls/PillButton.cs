using System.ComponentModel;
using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

public enum PillStyle
{
    /// <summary>Solid dark (light mode) or solid light (dark mode), like "+ New exhibit".</summary>
    Primary,

    /// <summary>Outlined, like "View profile" and "Cancel".</summary>
    Secondary,

    /// <summary>Solid accent color, used for theme-colored buttons in the Showcase.</summary>
    Accent,
}

/// <summary>A rounded pill button. Keeps the normal Button behavior (keyboard, AcceptButton, accessibility).</summary>
public class PillButton : Button, IThemedControl, Theming.IAutoFit
{
    private Animated? _hoverFade;

    private Animated HoverFade => _hoverFade ??= new Animated(this);
    private bool _pressed;
    private PillStyle _style = PillStyle.Secondary;
    private Color? _accentOverride;

    public PillButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Fonts.Body;
        Cursor = Cursors.Hand;
        Height = 36;
        Padding = new Padding(16, 0, 16, 0);
    }

    [DefaultValue(PillStyle.Secondary)]
    public PillStyle Style
    {
        get => _style;
        set
        {
            _style = value;
            Invalidate();
        }
    }

    /// <summary>Overrides the accent color (the exhibit theme in the Showcase).</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? AccentOverride
    {
        get => _accentOverride;
        set
        {
            _accentOverride = value;
            Invalidate();
        }
    }

    /// <summary>Sizes the button to fit its text plus padding.</summary>
    private int? _fitMinWidth;

    /// <summary>Re-fits to the text after the window was scaled (only if it was fitted before).</summary>
    public void Refit()
    {
        if (_fitMinWidth is int min)
            FitToText(min);
    }

    public void FitToText(int minWidth = 0)
    {
        _fitMinWidth = minWidth;
        Size text = TextRenderer.MeasureText(Text, Font);
        Width = Math.Max(Drawing.Scale(this, minWidth), text.Width + Padding.Horizontal + Drawing.Scale(this, 8));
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
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        _pressed = true;
        Invalidate();
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        base.OnEnabledChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);

        (Color fill, Color text, Color? border) = _style switch
        {
            PillStyle.Primary => (p.PrimaryButton, p.PrimaryButtonText, (Color?)null),
            PillStyle.Accent => (_accentOverride ?? p.Accent, Color.White, null),
            _ => (Drawing.BackgroundBehind(this), p.Text, p.Text),
        };

        if (!Enabled)
        {
            fill = _style == PillStyle.Secondary ? fill : Palette.Mix(fill, p.Background, 0.6);
            text = p.MutedText;
            border = _style == PillStyle.Secondary ? p.Border : null;
        }
        else if (_pressed)
        {
            fill = Palette.Mix(fill, p.MutedText, 0.25);
        }
        else if (HoverFade.Value > 0.001f)
        {
            Color hover = _style == PillStyle.Secondary ? p.SurfaceAlt : Palette.Mix(fill, p.MutedText, 0.15);
            fill = Palette.Mix(fill, hover, HoverFade.Value);
        }

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Drawing.FillPill(g, r, fill, border);

        if (Focused && ShowFocusCues)
        {
            using var path = Drawing.RoundedRect(RectangleF.Inflate(r, -2.5f, -2.5f), (r.Height - 5) / 2);
            using var pen = new Pen(p.Accent, 2f);
            g.DrawPath(pen, path);
        }

        Drawing.CenterText(g, Text, Font, text, ClientRectangle);
    }
}
