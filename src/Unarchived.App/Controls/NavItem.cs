using System.ComponentModel;
using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>A sidebar navigation entry: a lettered circle plus a label, highlighted when selected.</summary>
public class NavItem : Control, IThemedControl
{
    private bool _selected;
    private Animated? _hoverFade;

    private Animated HoverFade => _hoverFade ??= new Animated(this);

    private readonly Font? _letterFont;

    /// <param name="letterFont">An icon font for the circle (for example Segoe MDL2 Assets), or null for a letter.</param>
    public NavItem(string letter, string text, Font? letterFont = null)
    {
        _letterFont = letterFont;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Letter = letter;
        Text = text;
        TabStop = true;
        Font = Fonts.Body;
        Height = 40;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PageTab;
        AccessibleName = text;
    }

    public string Letter { get; }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            Invalidate();
        }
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

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Focus();
        base.OnMouseClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (_selected)
            Drawing.FillPill(g, r, p.Selection, radius: Drawing.Scale(this, 10));
        else if (HoverFade.Value > 0.001f)
            Drawing.FillPill(g, r, Palette.Mix(Drawing.BackgroundBehind(this), p.Text, 0.06 * HoverFade.Value), radius: Drawing.Scale(this, 10));

        if (Focused && ShowFocusCues)
        {
            using var path = Drawing.RoundedRect(RectangleF.Inflate(r, -1, -1), Drawing.Scale(this, 10));
            using var pen = new Pen(p.Accent, 1.5f);
            g.DrawPath(pen, path);
        }

        Color fore = _selected ? p.SelectionText : p.Text;
        int circle = Drawing.Scale(this, 24);
        int left = Drawing.Scale(this, 12);
        var circleRect = new Rectangle(left, (Height - circle) / 2, circle, circle);
        using (var pen = new Pen(_selected ? p.SelectionText : p.MutedText, 1.25f))
            g.DrawEllipse(pen, circleRect);
        Drawing.CenterText(g, Letter, _letterFont ?? Fonts.SmallBold, fore, circleRect);

        var textRect = new Rectangle(circleRect.Right + Drawing.Scale(this, 12), 0, Width - circleRect.Right - Drawing.Scale(this, 16), Height);
        TextRenderer.DrawText(g, Text, _selected ? Fonts.Label : Font, textRect, fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
